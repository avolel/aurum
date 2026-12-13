using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.Explanations;
using Aurum.App.DTOs.News;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Modules.Explanations;

/// <summary>
/// The queue in <c>explanations</c>: which row is next, attempts that survive a new scope, and a
/// result that leaves Waiting only with its factors and sources.
/// </summary>
[Collection(PostgresCollection.Name)]
public class ExplanationRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    // Far from the database's own clock, so now() would show up as a mismatch.
    private static readonly DateTimeOffset Queued = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Queued);

    // Children first: each table points at the next with Restrict.
    public Task InitializeAsync() => fixture.ClearAsync(
        "explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves", "news_articles");

    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record ExplanationRow(string Status, string? Reason, int? Confidence, DateTimeOffset? FinishedAt);

    private sealed record SourceRow(long NewsArticleId, int Position);

    // Opens a move and queues its explanation at the clock's time.
    private async Task<(long Id, long MoveId)> QueueAsync()
    {
        await using var scope = fixture.CreateScope(_clock);
        var services = scope.ServiceProvider;
        var now = _clock.GetUtcNow();

        var moveId = await services.GetRequiredService<IPriceMoveRepository>()
            .AddAsync(new NewPriceMove("XAUUSD", PriceEventDirection.Up, now.AddHours(-1), now, now), Ct);
        services.GetRequiredService<IExplanationRepository>().AddWaiting(moveId);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        var ids = await fixture.QueryAsync<long>($"""SELECT "Id" AS "Value" FROM explanations WHERE "MoveId" = {moveId}""");
        return (ids.Single(), moveId);
    }

    private async Task<List<long>> AddArticlesAsync(int count)
    {
        await using var scope = fixture.CreateScope(_clock);
        scope.ServiceProvider.GetRequiredService<INewsArticleRepository>().AddRange(Enumerable.Range(1, count)
            .Select(i => new NewNewsArticle("test", $"Gold story {i}", $"https://example.test/{i}", null, Queued)));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        return await fixture.QueryAsync<long>($"""SELECT "Id" AS "Value" FROM news_articles ORDER BY "Url" """);
    }

    private static NewExplanationResult Result(IReadOnlyList<NewExplanationFactor> factors, IReadOnlyList<long> sources) =>
        new(ExplanationStatus.Published, null, "Gold rose. The dollar fell.", 70, 85,
            "gemma3:12b", "sha256:abc", "0.12.0", "v1", "v1", 0.2, 42, 8192,
            "write prompt", "check prompt", "{}", "{}", factors, sources);

    // Saves the result in one transaction, as the pipeline will.
    private async Task SaveAsync(long id, NewExplanationResult result)
    {
        await using var scope = fixture.CreateScope(_clock);
        var services = scope.ServiceProvider;
        var explanations = services.GetRequiredService<IExplanationRepository>();

        await services.GetRequiredService<IUnitOfWork>().ExecuteInTransactionAsync(async token =>
        {
            await explanations.SaveResultAsync(id, result, _clock.GetUtcNow(), token);
            return true;
        }, Ct);
    }

    private async Task<ExplanationRow> RowAsync(long id) =>
        (await fixture.QueryAsync<ExplanationRow>(
            $"""SELECT "Status", "Reason", "Confidence", "FinishedAt" FROM explanations WHERE "Id" = {id}""")).Single();

    [Fact]
    public async Task Waiting_rows_come_oldest_first()
    {
        var first = await QueueAsync();
        _clock.Advance(TimeSpan.FromMinutes(1));
        var second = await QueueAsync();

        await using var scope = fixture.CreateScope(_clock);
        var explanations = scope.ServiceProvider.GetRequiredService<IExplanationRepository>();

        Assert.Equal(
            [
                new WaitingExplanation(first.Id, first.MoveId, 0, Queued),
                new WaitingExplanation(second.Id, second.MoveId, 0, Queued.AddMinutes(1)),
            ],
            await explanations.GetWaitingAsync(Ct));

        // A failed row leaves the queue, with its reason and time.
        await explanations.MarkFailedAsync(first.Id, "Ollama did not answer", _clock.GetUtcNow(), Ct);
        Assert.Equal(new ExplanationRow(ExplanationStatus.Failed, "Ollama did not answer", null, _clock.GetUtcNow()),
            await RowAsync(first.Id));
        Assert.Equal([new WaitingExplanation(second.Id, second.MoveId, 0, Queued.AddMinutes(1))],
            await explanations.GetWaitingAsync(Ct));

        await explanations.MarkFailedAsync(second.Id, "gave up", _clock.GetUtcNow(), Ct);
        Assert.Empty(await explanations.GetWaitingAsync(Ct));
    }

    [Fact]
    public async Task Attempts_survive_a_new_scope()
    {
        var (id, _) = await QueueAsync();
        var attemptAt = Queued.AddMinutes(3);

        await using (var scope = fixture.CreateScope(_clock))
        {
            var explanations = scope.ServiceProvider.GetRequiredService<IExplanationRepository>();
            Assert.Equal(1, await explanations.AddAttemptAsync(id, Queued.AddMinutes(2), Ct));
            Assert.Equal(2, await explanations.AddAttemptAsync(id, attemptAt, Ct));
        }

        await using var next = fixture.CreateScope(_clock);
        var waiting = Assert.Single(await next.ServiceProvider.GetRequiredService<IExplanationRepository>().GetWaitingAsync(Ct));
        Assert.Equal((id, 2), (waiting.Id, waiting.Attempts));

        // The raw SQL stamps the caller's time, never now().
        var updatedAt = await fixture.QueryAsync<DateTimeOffset>($"""SELECT "UpdatedAt" AS "Value" FROM explanations WHERE "Id" = {id}""");
        Assert.Equal(attemptAt, updatedAt.Single());
    }

    [Fact]
    public async Task Saved_result_leaves_waiting()
    {
        var (id, _) = await QueueAsync();
        var articles = await AddArticlesAsync(3);
        _clock.Advance(TimeSpan.FromMinutes(4));

        var cited = new[] { articles[2], articles[0], articles[1] };
        await SaveAsync(id, Result(
            [new("DollarStrength", 70, IsMain: true), new("TreasuryYields", 40, IsMain: false)], cited));

        Assert.Equal(new ExplanationRow(ExplanationStatus.Published, null, 70, Queued.AddMinutes(4)), await RowAsync(id));
        Assert.Equal(2, await fixture.CountRowsAsync("explanation_factors"));

        // Positions follow the order the model cited the articles in.
        var sources = await fixture.QueryAsync<SourceRow>(
            $"""SELECT "NewsArticleId", "Position" FROM explanation_sources ORDER BY "Position" """);
        Assert.Equal(cited.Select((articleId, i) => new SourceRow(articleId, i + 1)), sources);

        await using var scope = fixture.CreateScope(_clock);
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IExplanationRepository>().GetWaitingAsync(Ct));
    }

    [Fact]
    public async Task Second_main_cause_is_refused()
    {
        var (id, _) = await QueueAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(id, Result(
            [new("DollarStrength", 70, IsMain: true), new("TreasuryYields", 40, IsMain: true)], [])));

        // The whole save rolled back: the row still waits, with no factors.
        Assert.Equal(ExplanationStatus.Waiting, (await RowAsync(id)).Status);
        Assert.Equal(0, await fixture.CountRowsAsync("explanation_factors"));
    }
}
