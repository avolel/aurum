using Aurum.App.DTOs.Explanations;
using Aurum.App.DTOs.News;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>
/// Seeds moves, events, explanations and articles through the repositories, for the explanation
/// endpoint tests. Every row is stamped with <paramref name="clock"/>'s time.
/// </summary>
internal sealed class ExplanationSeeder(PostgresFixture fixture, TimeProvider clock)
{
    private static CancellationToken Ct => CancellationToken.None;

    // A negative waiting period switches that check off, so events can go in any order.
    private static readonly TimeSpan NoWaitingPeriod = TimeSpan.FromDays(-3650);

    private int _seeded;

    /// <summary>
    /// Opens <paramref name="count"/> moves and queues their explanations in one save, so they share
    /// a <c>CreatedAt</c>. Returned in Id order.
    /// </summary>
    public async Task<List<(long Id, long MoveId)>> QueueAsync(
        int count = 1, string symbol = SupportedSymbol.Gold, string direction = PriceEventDirection.Up)
    {
        await using var scope = fixture.CreateScope(clock);
        var services = scope.ServiceProvider;
        var now = clock.GetUtcNow();
        var moves = services.GetRequiredService<IPriceMoveRepository>();
        var explanations = services.GetRequiredService<IExplanationRepository>();

        var moveIds = new List<long>();
        for (var i = 0; i < count; i++)
        {
            moveIds.Add(await moves.AddAsync(new NewPriceMove(symbol, direction, now.AddHours(-1), now, now), Ct));
        }

        moveIds.ForEach(explanations.AddWaiting);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        var queued = new List<(long Id, long MoveId)>();
        foreach (var moveId in moveIds)
        {
            var ids = await fixture.QueryAsync<long>($"""SELECT "Id" AS "Value" FROM explanations WHERE "MoveId" = {moveId}""");
            queued.Add((ids.Single(), moveId));
        }

        return queued;
    }

    /// <summary>Saves a 5m event of <paramref name="deltaPercent"/> and points it at the move.</summary>
    public async Task AddEventAsync(long moveId, decimal deltaPercent, string symbol = SupportedSymbol.Gold)
    {
        await using var scope = fixture.CreateScope(clock);
        var events = scope.ServiceProvider.GetRequiredService<IPriceEventRepository>();
        var now = clock.GetUtcNow();

        // WindowEndedAt is unique per (Symbol, WindowCode).
        var endedAt = now.AddSeconds(++_seeded);
        var e = new NewPriceEvent(
            symbol, now, "5m", endedAt.AddMinutes(-5), endedAt,
            deltaPercent >= 0 ? PriceEventDirection.Up : PriceEventDirection.Down,
            2650m, 2650m * (1 + deltaPercent / 100), 2650m * deltaPercent / 100, deltaPercent, deltaPercent / 5,
            Volatility: null, SampleCount: 2, GoldApiIoSource.SourceCode, GoldApiIoSource.SourceCode,
            IsCrossSource: false, "default", "|5m| >= 0.25%");

        var eventId = await events.InsertUnlessRecentAsync(e, NoWaitingPeriod, now, Ct)
            ?? throw new InvalidOperationException("The seed event was not saved.");
        await events.SetMoveIdAsync(eventId, moveId, now, Ct);
    }

    /// <summary>Saves articles titled "Gold story 1", "Gold story 2"... and returns their Ids in that order.</summary>
    public async Task<List<long>> AddArticlesAsync(int count)
    {
        var urls = Enumerable.Range(1, count).Select(i => $"https://example.test/{++_seeded}").ToList();

        await using var scope = fixture.CreateScope(clock);
        scope.ServiceProvider.GetRequiredService<INewsArticleRepository>().AddRange(urls
            .Select((url, i) => new NewNewsArticle("fxstreet", $"Gold story {i + 1}", url, null, clock.GetUtcNow())));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        var ids = new List<long>();
        foreach (var url in urls)
        {
            ids.Add((await fixture.QueryAsync<long>($"""SELECT "Id" AS "Value" FROM news_articles WHERE "Url" = {url}""")).Single());
        }

        return ids;
    }

    /// <summary>Saves a Published result, citing <paramref name="sources"/> in that order.</summary>
    public async Task PublishAsync(long id, IReadOnlyList<NewExplanationFactor> factors, IReadOnlyList<long> sources)
    {
        var result = new NewExplanationResult(
            ExplanationStatus.Published, null, "Gold rose. The dollar fell.", factors.Single(f => f.IsMain).Confidence, 85,
            "gemma3:12b", "sha256:abc", "0.12.0", "v1", "v2", 0.2, 42, 8192,
            "write prompt", "check prompt", "{}", "{}", factors, sources);

        await using var scope = fixture.CreateScope(clock);
        var explanations = scope.ServiceProvider.GetRequiredService<IExplanationRepository>();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteInTransactionAsync(async token =>
        {
            await explanations.SaveResultAsync(id, result, clock.GetUtcNow(), token);
            return true;
        }, Ct);
    }

    public async Task MarkFailedAsync(long id, string reason)
    {
        await using var scope = fixture.CreateScope(clock);
        await scope.ServiceProvider.GetRequiredService<IExplanationRepository>()
            .MarkFailedAsync(id, reason, clock.GetUtcNow(), Ct);
    }
}
