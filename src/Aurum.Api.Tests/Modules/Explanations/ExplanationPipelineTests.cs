using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Explanations;
using Aurum.App.DTOs.Explanations;
using Aurum.App.DTOs.News;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.AI.Ollama;
using Aurum.App.Infrastructure.AI.Ollama.Answers;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Macro;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.PastMoves;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Polly.Timeout;

namespace Aurum.Api.Tests.Modules.Explanations;

/// <summary>
/// One attempt at a waiting row, against the real Postgres, with <see cref="FakeOllamaClient"/>:
/// the status, the reason, attempts, and a row that leaves Waiting only with its whole result.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ExplanationPipelineTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private const int MaxAttempts = 2;
    private const int PassScore = 60;
    private const string EmbedModel = "nomic-embed-text";

    // Detection. The move started 30 minutes before; its one event 15 minutes before.
    private static readonly DateTimeOffset Queued = new(2026, 7, 15, 13, 30, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Queued);
    private readonly FakeOllamaClient _ollama = new();
    private readonly ListAppLog<ExplanationPipeline> _log = new();
    private readonly RecordingExplanationBroadcaster _broadcaster = new();

    public Task InitializeAsync()
    {
        _ollama.EmbedAny(Enumerable.Repeat(0.1f, 768).ToArray());
        _ollama.Answer(OllamaJob.Check, new CheckAnswer(90, GivesAdvice: false, "Backed by the background."));
        return ClearAsync();
    }

    // Also after: a live move_embeddings row would stop other classes clearing price_moves.
    public Task DisposeAsync() => ClearAsync();

    // Children first: each table points at the next with Restrict. macro_observations go with macro_series.
    private Task ClearAsync() => fixture.ClearAsync(
        "explanation_sources", "explanation_factors", "explanations", "move_embeddings", "price_events",
        "price_moves", "news_articles", "macro_series", "macro_releases");

    private sealed record Row(string Status, string? Reason, int Attempts, int? CheckScore);

    private sealed record Recorded(
        string Model, string ModelDigest, string OllamaVersion, string ExplainPromptVersion, string CheckPromptVersion,
        double Temperature, int Seed, int ContextWindow, string WritePrompt, string CheckPrompt);

    private sealed record Factor(string Cause, int Confidence, bool IsMain);

    private sealed record Embedding(long? MoveId, string Source, DateTimeOffset OccurredAt, string Text, string Model);

    private static ExplanationAnswer Answer(params int[] articles) => new(
        "Gold rose after a soft inflation report. The dollar fell.",
        new CauseAnswer(Cause.InflationData, 90),
        [new CauseAnswer(Cause.DollarStrength, 60)],
        articles);

    /// <summary>A move with one event, its waiting row, and <paramref name="articles"/> news articles.</summary>
    /// <returns>The row, and the article Ids newest first: article [n] is item n - 1.</returns>
    private async Task<(WaitingExplanation Row, List<long> ArticleIds)> QueueAsync(int articles = 4)
    {
        await using var scope = fixture.CreateScope(_clock);
        var services = scope.ServiceProvider;
        var startedAt = Queued.AddMinutes(-30);
        var firstEventAt = Queued.AddMinutes(-15);

        var moveId = await services.GetRequiredService<IPriceMoveRepository>().AddAsync(
            new NewPriceMove(SupportedSymbol.Gold, PriceEventDirection.Up, startedAt, firstEventAt, firstEventAt), Ct);

        var priceEvents = services.GetRequiredService<IPriceEventRepository>();
        var e = TestEvents.Gold(DeltaWindow.FifteenMinutes, firstEventAt);
        var eventId = await priceEvents.InsertUnlessRecentAsync(e, TimeSpan.Zero, firstEventAt, Ct)
            ?? throw new InvalidOperationException("The test event was not stored.");
        await priceEvents.SetMoveIdAsync(eventId, moveId, firstEventAt, Ct);

        services.GetRequiredService<INewsArticleRepository>().AddRange(Enumerable.Range(1, articles)
            .Select(i => new NewNewsArticle("test", $"Gold story {i}", $"https://example.test/{i}", $"Extract {i}",
                startedAt.AddMinutes(-10 * i))));
        services.GetRequiredService<IExplanationRepository>().AddWaiting(moveId);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);

        var row = Assert.Single(await services.GetRequiredService<IExplanationRepository>().GetWaitingAsync(Ct));
        var ids = await fixture.QueryAsync<long>(
            $"""SELECT "Id" AS "Value" FROM news_articles ORDER BY "PublishedAt" DESC""");
        return (row, ids);
    }

    private async Task RunAsync(WaitingExplanation row, int charBudget = 100_000)
    {
        var ollamaOptions = new OllamaOptions();
        ollamaOptions.Jobs[OllamaJob.Embed] = new() { Model = EmbedModel, ContextWindow = 2048 };

        await using var scope = fixture.CreateScope(_clock);
        var services = scope.ServiceProvider;
        var pipeline = new ExplanationPipeline(
            services.GetRequiredService<IExplanationRepository>(),
            services.GetRequiredService<IPriceMoveRepository>(),
            services.GetRequiredService<IPriceEventRepository>(),
            services.GetRequiredService<IMacroRepository>(),
            services.GetRequiredService<INewsArticleRepository>(),
            services.GetRequiredService<IMoveEmbeddingRepository>(),
            services.GetRequiredService<IUnitOfWork>(),
            _ollama,
            _clock,
            Options.Create(new ExplanationOptions
            {
                MaxAttempts = MaxAttempts,
                CheckPassScore = PassScore,
                BackgroundCharBudget = charBudget,
                SimilarMoves = 5,
            }),
            Options.Create(ollamaOptions),
            _broadcaster,
            _log);

        await pipeline.ExplainOnceAsync(row, Ct);
    }

    private async Task<Row> RowAsync(long id) => (await fixture.QueryAsync<Row>(
        $"""SELECT "Status", "Reason", "Attempts", "CheckScore" FROM explanations WHERE "Id" = {id}""")).Single();

    [Fact]
    public async Task Passing_check_publishes()
    {
        var (row, articleIds) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(3, 1, 2));

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.Published, null, 1, 90), await RowAsync(row.Id));
        Assert.Equal(
            [new Factor("InflationData", 90, IsMain: true), new Factor("DollarStrength", 60, IsMain: false)],
            await fixture.QueryAsync<Factor>(
                $"""SELECT "Cause", "Confidence", "IsMain" FROM explanation_factors ORDER BY "Confidence" DESC"""));

        // The model's numbers become article Ids, in the order it cited them.
        Assert.Equal([articleIds[2], articleIds[0], articleIds[1]], await fixture.QueryAsync<long>(
            $"""SELECT "NewsArticleId" AS "Value" FROM explanation_sources ORDER BY "Position" """));
        Assert.Contains(_log.Entries, e => e.Action == "ExplanationSaved");
    }

    [Fact]
    public async Task Low_score_is_awaiting_confirmation()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));
        _ollama.Answer(OllamaJob.Check, new CheckAnswer(PassScore - 1, GivesAdvice: false, "Article 2 is off topic."));

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.AwaitingConfirmation,
                "check score 59 is below 60: Article 2 is off topic.", 1, 59),
            await RowAsync(row.Id));
    }

    [Fact]
    public async Task Advice_is_awaiting_confirmation()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));
        _ollama.Answer(OllamaJob.Check, new CheckAnswer(95, GivesAdvice: true, "It tells readers to buy."));

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.AwaitingConfirmation,
                "the check found advice: It tells readers to buy.", 1, 95),
            await RowAsync(row.Id));
    }

    [Fact]
    public async Task Two_articles_is_awaiting_confirmation_with_reason()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2));

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.AwaitingConfirmation, "only 2 supporting articles", 1, 90),
            await RowAsync(row.Id));
        Assert.Equal(2, await fixture.CountRowsAsync("explanation_sources"));
    }

    [Fact]
    public async Task Misfit_answer_uses_an_attempt_and_stays_waiting()
    {
        var (row, _) = await QueueAsync(articles: 4);
        _ollama.Answer(OllamaJob.Write, Answer(1, 5));

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.Waiting, null, 1, null), await RowAsync(row.Id));
        Assert.Equal(0, await fixture.CountRowsAsync("explanation_factors"));
        var failed = Assert.Single(_log.Entries, e => e.Action == "ExplanationAttemptFailed");
        Assert.Contains("article number 5 was not given (1 to 4)", failed.Details);

        // The check never ran on an answer that didn't fit.
        Assert.DoesNotContain(_ollama.Calls, c => c.Job == OllamaJob.Check);
    }

    [Fact]
    public async Task Article_cut_from_the_background_cannot_be_cited()
    {
        var (row, _) = await QueueAsync(articles: 4);
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));

        // The full background is about 630 characters, about 55 per article: this keeps two.
        await RunAsync(row, charBudget: 540);

        Assert.Equal(ExplanationStatus.Waiting, (await RowAsync(row.Id)).Status);
        Assert.Contains(_log.Entries,
            e => e.Action == "ExplanationBackgroundCut" && e.Details!.Contains("news: 2 of 4 cut"));
        Assert.Contains(_log.Entries,
            e => e.Action == "ExplanationAttemptFailed" && e.Details!.Contains("article number 3 was not given"));
    }

    [Fact]
    public async Task Last_attempt_marks_failed_with_reason()
    {
        var (row, _) = await QueueAsync();
        _ollama.Fail(OllamaJob.Write, new HttpRequestException("Connection refused."));

        await RunAsync(row);
        Assert.Equal(new Row(ExplanationStatus.Waiting, null, 1, null), await RowAsync(row.Id));

        await RunAsync(row);
        Assert.Equal(new Row(ExplanationStatus.Failed, "attempt 2 of 2 failed: Connection refused.", 2, null),
            await RowAsync(row.Id));
        Assert.Single(_log.Entries, e => e.Action == "ExplanationFailed" && e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Ollama_timeout_uses_an_attempt_and_stays_waiting()
    {
        var (row, _) = await QueueAsync();
        _ollama.Fail(OllamaJob.Write, new TimeoutRejectedException("The operation didn't complete within the allowed timeout."));

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.Waiting, null, 1, null), await RowAsync(row.Id));
        Assert.Single(_log.Entries, e => e.Action == "ExplanationAttemptFailed");
    }

    [Fact]
    public async Task Stalled_ollama_reply_uses_an_attempt_and_stays_waiting()
    {
        var (row, _) = await QueueAsync();
        // What HttpClient throws when its own timeout ends a stalled body.
        _ollama.Fail(OllamaJob.Write, new TaskCanceledException("The request was canceled.", new TimeoutException()));

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.Waiting, null, 1, null), await RowAsync(row.Id));
        Assert.Single(_log.Entries, e => e.Action == "ExplanationAttemptFailed");
    }

    [Fact]
    public async Task Bug_is_thrown_and_leaves_row_waiting()
    {
        var (row, _) = await QueueAsync();
        _ollama.Fail(OllamaJob.Write, new NullReferenceException());

        // On every attempt, even the last: a bug must not turn the queue Failed.
        await Assert.ThrowsAsync<NullReferenceException>(() => RunAsync(row));
        await Assert.ThrowsAsync<NullReferenceException>(() => RunAsync(row));

        Assert.Equal(new Row(ExplanationStatus.Waiting, null, 2, null), await RowAsync(row.Id));
        Assert.DoesNotContain(_log.Entries, e => e.Action is "ExplanationAttemptFailed" or "ExplanationFailed");
    }

    [Fact]
    public async Task Missing_move_fails_at_once()
    {
        var (row, _) = await QueueAsync();

        await RunAsync(row with { MoveId = -1 });

        // On the first attempt, not the last.
        Assert.Equal(new Row(ExplanationStatus.Failed, "move -1 is missing.", 1, null), await RowAsync(row.Id));
        Assert.Empty(_ollama.Calls);
    }

    [Fact]
    public async Task Attempt_after_the_last_marks_failed_without_asking_ollama()
    {
        var (row, _) = await QueueAsync();

        // Both attempts were counted, but the process died before either finished.
        await using (var scope = fixture.CreateScope(_clock))
        {
            var explanations = scope.ServiceProvider.GetRequiredService<IExplanationRepository>();
            await explanations.AddAttemptAsync(row.Id, Queued, Ct);
            await explanations.AddAttemptAsync(row.Id, Queued, Ct);
        }

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.Failed, "stopped after 2 attempts; the last one did not finish.", 3, null),
            await RowAsync(row.Id));
        Assert.Empty(_ollama.Calls);
    }

    [Fact]
    public async Task Failed_save_leaves_row_waiting_and_no_factors()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));

        await fixture.AddRaiseTriggerAsync("explanation_sources", "true");
        try
        {
            await RunAsync(row);
        }
        finally
        {
            await fixture.DropTriggerAsync("explanation_sources");
        }

        // The factors were written before the sources, and rolled back with them.
        Assert.Equal(new Row(ExplanationStatus.Waiting, null, 1, null), await RowAsync(row.Id));
        Assert.Equal(0, await fixture.CountRowsAsync("explanation_factors"));
        Assert.Single(_log.Entries, e => e.Action == "ExplanationAttemptFailed");

        // Nothing after the save runs for a row that wasn't saved.
        Assert.Equal(0, await fixture.CountRowsAsync("move_embeddings"));
        Assert.Empty(_broadcaster.Sent);
    }

    [Fact]
    public async Task Live_embedding_is_added_after_save()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));

        await RunAsync(row);

        // The text the search embedded, stored once: no second embed call.
        var embed = Assert.Single(_ollama.Calls, c => c.Method == nameof(IOllamaClient.EmbedAsync));
        Assert.Equal(
            [new Embedding(row.MoveId, MoveEmbeddingSources.Live, Queued.AddMinutes(-30), embed.Text, EmbedModel)],
            await fixture.QueryAsync<Embedding>(
                $"""SELECT "MoveId", "Source", "OccurredAt", "Text", "Model" FROM move_embeddings"""));
    }

    [Fact]
    public async Task Ready_is_broadcast_to_the_symbol_group()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2));

        await RunAsync(row);

        Assert.Equal(
            [new RecordingExplanationBroadcaster.Ready(SupportedSymbol.Gold, row.Id, ExplanationStatus.AwaitingConfirmation)],
            _broadcaster.Sent);
    }

    [Fact]
    public async Task Failing_broadcast_leaves_saved_row_and_error_log()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));
        _broadcaster.Throw = new InvalidOperationException("Hub is down.");

        await RunAsync(row);

        Assert.Equal(new Row(ExplanationStatus.Published, null, 1, 90), await RowAsync(row.Id));
        Assert.Single(_log.Entries, e => e.Action == "ExplanationBroadcastFailed" && e.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Failing_embedding_insert_still_broadcasts()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));

        await fixture.AddRaiseTriggerAsync("move_embeddings", "true");
        try
        {
            await RunAsync(row);
        }
        finally
        {
            await fixture.DropTriggerAsync("move_embeddings");
        }

        Assert.Equal(ExplanationStatus.Published, (await RowAsync(row.Id)).Status);
        Assert.Single(_log.Entries, e => e.Action == "ExplanationEmbeddingFailed" && e.Level == LogLevel.Error);
        Assert.Single(_broadcaster.Sent);
    }

    [Fact]
    public async Task Saved_row_records_prompts_versions_digest_and_seed()
    {
        var (row, _) = await QueueAsync();
        _ollama.Answer(OllamaJob.Write, Answer(1, 2, 3));

        await RunAsync(row);

        var write = Assert.Single(_ollama.Calls, c => c.Job == OllamaJob.Write);
        var check = Assert.Single(_ollama.Calls, c => c.Job == OllamaJob.Check);
        var expectedCheck = $"# Background\n{write.Text}\n\n# Explanation\n" +
            (await fixture.QueryAsync<string>(
                $"""SELECT "WriteAnswerJson" AS "Value" FROM explanations WHERE "Id" = {row.Id}""")).Single();
        Assert.Equal(expectedCheck, check.Text);

        var recorded = (await fixture.QueryAsync<Recorded>($"""
            SELECT "Model", "ModelDigest", "OllamaVersion", "ExplainPromptVersion", "CheckPromptVersion",
                   "Temperature", "Seed", "ContextWindow", "WritePrompt", "CheckPrompt"
              FROM explanations WHERE "Id" = {row.Id}
            """)).Single();
        Assert.Equal(new Recorded(
                FakeOllamaClient.ModelFor(OllamaJob.Write), "sha256:fake-write", FakeOllamaClient.OllamaVersion,
                PromptTemplate.Load("explain").Version, PromptTemplate.Load("check").Version,
                FakeOllamaClient.Temperature, FakeOllamaClient.Seed, FakeOllamaClient.ContextWindow,
                write.Text, check.Text),
            recorded);
    }
}
