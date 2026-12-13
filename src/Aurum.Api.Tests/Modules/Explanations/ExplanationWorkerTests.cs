using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Explanations;
using Aurum.App.DTOs.News;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.AI.Ollama;
using Aurum.App.Infrastructure.AI.Ollama.Answers;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Modules.Explanations;

/// <summary>
/// The loop over the queue, against the real Postgres, with <see cref="FakeOllamaClient"/>: passes,
/// a scope per row, and a bug that stops the worker instead of failing every row.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ExplanationWorkerTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly DateTimeOffset Queued = new(2026, 7, 15, 13, 30, 0, TimeSpan.Zero);

    // Two days before: its news window ends long before any article in these tests.
    private static readonly DateTimeOffset OldQueued = Queued.AddDays(-2);

    private readonly FakeTimeProvider _clock = new(OldQueued);
    private readonly FakeOllamaClient _ollama = new();
    private readonly ListAppLog<ExplanationWorker> _log = new();
    private readonly ExplanationWorkerState _state = new();

    public Task InitializeAsync()
    {
        _ollama.EmbedAny(Enumerable.Repeat(0.1f, 768).ToArray());
        _ollama.Answer(OllamaJob.Write, new ExplanationAnswer(
            "Gold rose after a soft inflation report. The dollar fell.",
            new CauseAnswer(Cause.InflationData, 90), [], [1, 2, 3]));
        _ollama.Answer(OllamaJob.Check, new CheckAnswer(90, GivesAdvice: false, "Backed by the background."));
        return ClearAsync();
    }

    // Also after: a live move_embeddings row would stop other classes clearing price_moves.
    public Task DisposeAsync() => ClearAsync();

    private Task ClearAsync() => fixture.ClearAsync(
        "explanation_sources", "explanation_factors", "explanations", "move_embeddings", "price_events",
        "price_moves", "news_articles", "macro_series", "macro_releases");

    private sealed record Row(long Id, string Status, int Attempts);

    /// <summary>A move detected now, with one event, and its waiting row. Returns the row's Id.</summary>
    private async Task<long> QueueAsync()
    {
        var now = _clock.GetUtcNow();
        await using var scope = fixture.CreateScope(_clock);
        var services = scope.ServiceProvider;

        var moveId = await services.GetRequiredService<IPriceMoveRepository>().AddAsync(
            new NewPriceMove(SupportedSymbol.Gold, PriceEventDirection.Up, now.AddMinutes(-30), now.AddMinutes(-15),
                now.AddMinutes(-15)), Ct);

        var priceEvents = services.GetRequiredService<IPriceEventRepository>();
        var e = TestEvents.Gold(DeltaWindow.FifteenMinutes, now.AddMinutes(-15));
        var eventId = await priceEvents.InsertUnlessRecentAsync(e, TimeSpan.Zero, e.DetectedAt, Ct)
            ?? throw new InvalidOperationException("The test event was not stored.");
        await priceEvents.SetMoveIdAsync(eventId, moveId, e.DetectedAt, Ct);

        services.GetRequiredService<IExplanationRepository>().AddWaiting(moveId);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        return (await fixture.QueryAsync<long>(
            $"""SELECT "Id" AS "Value" FROM explanations WHERE "MoveId" = {moveId}""")).Single();
    }

    /// <summary>Four articles just before <see cref="Queued"/>: inside its window, outside <see cref="OldQueued"/>'s.</summary>
    private async Task AddArticlesAsync()
    {
        await using var scope = fixture.CreateScope(_clock);
        scope.ServiceProvider.GetRequiredService<INewsArticleRepository>().AddRange(Enumerable.Range(1, 4)
            .Select(i => new NewNewsArticle("test", $"Gold story {i}", $"https://example.test/{i}", null,
                Queued.AddMinutes(-40 - i))));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
    }

    /// <summary>Two rows that fit: the old one queued first, both explainable.</summary>
    private async Task<(long First, long Second)> QueueTwoAtQueuedAsync()
    {
        _clock.SetUtcNow(Queued);
        await AddArticlesAsync();
        var first = await QueueAsync();
        _clock.Advance(TimeSpan.FromSeconds(1));
        var second = await QueueAsync();
        return (first, second);
    }

    private ExplanationWorker Build()
    {
        var ollamaOptions = new OllamaOptions();
        ollamaOptions.Jobs[OllamaJob.Embed] = new() { Model = "nomic-embed-text", ContextWindow = 2048 };

        var scopes = fixture.CreateScopeFactory(_clock, register: services =>
        {
            services.AddSingleton<IOllamaClient>(_ollama);
            services.AddSingleton<IExplanationBroadcaster>(new RecordingExplanationBroadcaster());
            services.AddSingleton<IAppLogService<ExplanationPipeline>>(new ListAppLog<ExplanationPipeline>());
            services.AddSingleton(Options.Create(Settings));
            services.AddSingleton(Options.Create(ollamaOptions));
            services.AddScoped<ExplanationPipeline>();
        });

        return new ExplanationWorker(scopes, _clock, Options.Create(Settings), _state, _log);
    }

    private static ExplanationOptions Settings => new()
    {
        PollInterval = PollInterval,
        MaxAttempts = 2,
        CheckPassScore = 60,
        BackgroundCharBudget = 100_000,
        SimilarMoves = 5,
    };

    private Task<List<Row>> RowsAsync() =>
        fixture.QueryAsync<Row>($"""SELECT "Id", "Status", "Attempts" FROM explanations ORDER BY "Id" """);

    /// <summary>
    /// Polls on the real clock until <paramref name="expected"/> holds. Moves the fake clock on a
    /// pass each time, so a test needn't know whether the worker has reached its wait yet.
    /// </summary>
    private async Task WaitForAsync(Func<List<Row>, bool> expected, string because, bool advance = false)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (expected(await RowsAsync()))
            {
                return;
            }

            if (advance)
            {
                _clock.Advance(PollInterval);
            }

            await Task.Delay(25, Ct);
        }

        Assert.Fail($"Timed out waiting for {because}.");
    }

    [Fact]
    public async Task Waiting_rows_after_restart_are_explained()
    {
        // Queued before the worker starts, as after a restart.
        var (first, second) = await QueueTwoAtQueuedAsync();
        var worker = Build();

        await worker.StartAsync(Ct);
        try
        {
            await WaitForAsync(rows => rows.All(r => r.Status == ExplanationStatus.Published), "both rows to publish");
        }
        finally
        {
            await worker.StopAsync(Ct);
        }

        Assert.Equal([new Row(first, ExplanationStatus.Published, 1), new Row(second, ExplanationStatus.Published, 1)],
            await RowsAsync());
        Assert.Null(_state.StoppedReason);
    }

    [Fact]
    public async Task One_failing_move_does_not_stop_the_next()
    {
        // The old row's window has no articles, so its answer cites ones it wasn't given.
        var failing = await QueueAsync();
        _clock.SetUtcNow(Queued);
        await AddArticlesAsync();
        var fitting = await QueueAsync();
        var worker = Build();

        await worker.StartAsync(Ct);
        try
        {
            // The first pass: the failing row first, then the next one anyway.
            await WaitForAsync(rows => rows.Single(r => r.Id == fitting).Status == ExplanationStatus.Published,
                "the second row to publish");
            Assert.Equal(new Row(failing, ExplanationStatus.Waiting, 1), (await RowsAsync()).Single(r => r.Id == failing));

            // One attempt per pass: its last one comes a pass later.
            await WaitForAsync(rows => rows.Single(r => r.Id == failing).Status == ExplanationStatus.Failed,
                "the failing row to run out of attempts", advance: true);
        }
        finally
        {
            await worker.StopAsync(Ct);
        }

        Assert.Equal(new Row(failing, ExplanationStatus.Failed, 2), (await RowsAsync()).Single(r => r.Id == failing));
    }

    [Fact]
    public async Task Failed_save_is_not_written_by_the_next_row()
    {
        var (first, second) = await QueueTwoAtQueuedAsync();
        var worker = Build();

        // Only the first row's sources are refused.
        await fixture.AddRaiseTriggerAsync("explanation_sources", $"""NEW."ExplanationId" = {first}""");
        try
        {
            await worker.StartAsync(Ct);
            await WaitForAsync(rows => rows.Single(r => r.Id == second).Status == ExplanationStatus.Published,
                "the second row to publish");
            await worker.StopAsync(Ct);
        }
        finally
        {
            await fixture.DropTriggerAsync("explanation_sources");
        }

        // In one shared scope, the second save would have written the first row's factors and sources
        // again, and failed on the same trigger.
        Assert.Equal(new Row(first, ExplanationStatus.Waiting, 1), (await RowsAsync()).Single(r => r.Id == first));
        Assert.Equal([second], await fixture.QueryAsync<long>(
            $"""SELECT DISTINCT "ExplanationId" AS "Value" FROM explanation_factors"""));
        Assert.Equal([second], await fixture.QueryAsync<long>(
            $"""SELECT DISTINCT "ExplanationId" AS "Value" FROM explanation_sources"""));
    }

    [Fact]
    public async Task Bug_stops_the_worker_and_leaves_rows_waiting()
    {
        var (first, second) = await QueueTwoAtQueuedAsync();
        _ollama.Fail(OllamaJob.Write, new NullReferenceException());
        var worker = Build();

        await worker.StartAsync(Ct);
        await worker.ExecuteTask!.WaitAsync(Timeout, Ct);

        // Later passes would have tried again: there are none.
        _clock.Advance(PollInterval * 3);
        await worker.StopAsync(Ct);

        Assert.Equal([new Row(first, ExplanationStatus.Waiting, 1), new Row(second, ExplanationStatus.Waiting, 0)],
            await RowsAsync());
        Assert.Single(_log.Entries, e => e.Action == "ExplanationWorkerStopped");
        // What /health/ready reads.
        Assert.NotNull(_state.StoppedReason);
    }
}
