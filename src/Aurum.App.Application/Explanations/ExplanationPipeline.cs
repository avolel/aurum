using Aurum.App.Application.Macro.Handlers.Queries;
using Aurum.App.Application.Macro.Queries;
using Aurum.App.Application.PastMoves;
using Aurum.App.DTOs.Explanations;
using Aurum.App.DTOs.PastMoves;
using Aurum.App.Infrastructure.AI.Ollama;
using Aurum.App.Infrastructure.AI.Ollama.Answers;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Macro;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.PastMoves;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Aurum.App.Application.Explanations;

/// <summary>
/// One attempt at one waiting explanation: gather the background, write, check, save. A row leaves
/// Waiting only in the transaction that saves its result, or when it is marked Failed.
/// </summary>
/// <remarks>
/// Scoped, and given a new scope per row: a failed save leaves tracked entities in the DbContext.
/// </remarks>
public sealed class ExplanationPipeline(
    IExplanationRepository explanations,
    IPriceMoveRepository moves,
    IPriceEventRepository events,
    IMacroRepository macro,
    INewsArticleRepository news,
    IMoveEmbeddingRepository embeddings,
    IUnitOfWork unitOfWork,
    IOllamaClient ollama,
    TimeProvider clock,
    IOptions<ExplanationOptions> options,
    IOptions<OllamaOptions> ollamaOptions,
    IExplanationBroadcaster broadcaster,
    IAppLogService<ExplanationPipeline> logger)
{
    /// <summary>Fewer cited articles publish as AwaitingConfirmation (decision 1).</summary>
    public const int MinArticles = 3;

    /// <exception cref="Exception">Anything <see cref="IsTransient"/> doesn't list: a bug. The attempt
    /// is counted and the row stays Waiting.</exception>
    public async Task ExplainOnceAsync(WaitingExplanation row, CancellationToken ct)
    {
        var maxAttempts = options.Value.MaxAttempts;

        // Saved before the work, so an attempt that crashes the process is still counted.
        var attempt = await explanations.AddAttemptAsync(row.Id, clock.GetUtcNow(), ct);
        if (attempt > maxAttempts)
        {
            // Only reached when the last attempt never got to its catch below.
            await FailAsync(row, $"stopped after {maxAttempts} attempts; the last one did not finish.", null, ct);
            return;
        }

        NewExplanationResult result;
        NewMoveEmbedding embedding;
        string symbol;
        try
        {
            (result, embedding, symbol) = await ExplainAsync(row, ct);

            await unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                await explanations.SaveResultAsync(row.Id, result, clock.GetUtcNow(), token);
                return true;
            }, ct);

            await logger.LogAsync(LogType.SystemLog, "ExplanationSaved",
                $"Explanation {row.Id} for move {row.MoveId} saved as {result.Status}"
                + (result.Reason is null ? "." : $": {result.Reason}"),
                level: LogLevel.Information, ct: ct);
        }
        // No attempt can fix it, so it fails now instead of using up the rest.
        catch (CannotExplainException ex) when (!ct.IsCancellationRequested)
        {
            await FailAsync(row, ex.Message, null, ct);
            return;
        }
        // Not when stopping: the attempt is counted and the row waits for the next start.
        // Only outside trouble uses an attempt. Anything else is a bug: it goes up to the caller,
        // so it stops the worker instead of quietly failing every waiting row.
        catch (Exception ex) when (!ct.IsCancellationRequested && IsTransient(ex))
        {
            if (attempt < maxAttempts)
            {
                await logger.LogErrorAsync("ExplanationAttemptFailed", ex,
                    details: $"Explanation {row.Id} for move {row.MoveId}, attempt {attempt} of {maxAttempts}: {ex.Message}",
                    logType: LogType.SystemLog, ct: ct);
            }
            else
            {
                await FailAsync(row, $"attempt {attempt} of {maxAttempts} failed: {ex.Message}", ex, ct);
            }
            return;
        }

        await AfterSaveAsync(row, result.Status, embedding, symbol, ct);
    }

    /// <summary>
    /// The explanation is saved, so nothing here may undo it or use an attempt: each step is logged
    /// on failure and skipped. Any exception, not only outside trouble: the row is already safe.
    /// </summary>
    private async Task AfterSaveAsync(
        WaitingExplanation row, string status, NewMoveEmbedding embedding, string symbol, CancellationToken ct)
    {
        // Explained moves join the search, so later moves can find them (D-33).
        try
        {
            await embeddings.InsertAsync(embedding, clock.GetUtcNow(), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            await logger.LogErrorAsync("ExplanationEmbeddingFailed", ex,
                details: $"Move {row.MoveId}'s explanation {row.Id} is saved, but the move wasn't added to the search: {ex.Message}",
                logType: LogType.SystemLog, ct: ct);
        }

        try
        {
            await broadcaster.PublishReadyAsync(symbol, row.Id, status, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            await logger.LogErrorAsync("ExplanationBroadcastFailed", ex,
                details: $"Explanation {row.Id} is saved, but connected apps weren't told: {ex.Message}",
                logType: LogType.SystemLog, ct: ct);
        }
    }

    /// <returns>The result, the move's search row reusing the vector already made, and its symbol.</returns>
    private async Task<(NewExplanationResult, NewMoveEmbedding, string Symbol)> ExplainAsync(
        WaitingExplanation row, CancellationToken ct)
    {
        var settings = options.Value;

        var move = await moves.GetAsync(row.MoveId, ct)
            ?? throw new CannotExplainException($"move {row.MoveId} is missing.");
        var moveEvents = await events.GetByMoveAsync(move.Id, ct);
        var windows = BackgroundBuilder.Windows(move, row.QueuedAt);

        // Called directly, as the seeder does: this isn't a request, so MediatR's pipeline adds nothing.
        var daily = await new GetMacroSnapshotQueryHandler(macro, clock)
            .Handle(new GetMacroSnapshotQuery(windows.SnapshotAsOf), ct);

        // The same text as a seed move's, so the search compares like with like (D-33).
        var facts = MoveFacts.FromLiveMove(move, moveEvents, daily);
        var moveText = MoveText.Describe(facts);
        var vector = await ollama.EmbedAsync(moveText, ct);
        var embedModel = ollamaOptions.Value.Jobs[OllamaJob.Embed].Model;
        var similar = await embeddings.FindNearestAsync(vector, embedModel, settings.SimilarMoves, move.Id, ct);

        var background = BackgroundBuilder.Build(
            move,
            moveEvents,
            await macro.GetReleasesBetweenAsync(windows.ReleasesFrom, windows.To, ct),
            await macro.GetReleasedBetweenAsync(windows.ReleasesFrom, windows.To, ct),
            daily,
            similar,
            await news.GetPublishedBetweenAsync(windows.NewsFrom, windows.To, ct),
            settings.BackgroundCharBudget);

        if (background.Cut.Count > 0)
        {
            await logger.LogAsync(LogType.SystemLog, "ExplanationBackgroundCut",
                $"Explanation {row.Id}: {string.Join("; ", background.Cut)}.",
                level: LogLevel.Warning, ct: ct);
        }

        var (explainPrompt, explainVersion) = PromptTemplate.Load("explain");
        var (checkPrompt, checkVersion) = PromptTemplate.Load("check");

        var write = await ollama.ChatAsync<ExplanationAnswer>(OllamaJob.Write, explainPrompt, background.Text, ct);

        // The count after cutting: a number for an article the model never saw is made up.
        if (AnswerRules.Problem(write.Value, background.NumberedArticles.Count) is { } problem)
        {
            throw new OllamaAnswerException($"The answer doesn't fit: {problem}.", write.RawJson);
        }

        // The layout check.v1.md describes.
        var checkUser = $"# Background\n{background.Text}\n\n# Explanation\n{write.RawJson}";
        var check = await ollama.ChatAsync<CheckAnswer>(OllamaJob.Check, checkPrompt, checkUser, ct);

        // The Write model: it wrote the explanation. The Check model's digest isn't kept.
        var model = await ollama.GetModelInfoAsync(OllamaJob.Write, ct);

        var answer = write.Value;
        var reason = Reason(answer, check.Value, settings.CheckPassScore);

        var result = new NewExplanationResult(
            reason is null ? ExplanationStatus.Published : ExplanationStatus.AwaitingConfirmation,
            reason,
            answer.Summary,
            answer.MainCause.Confidence,
            check.Value.Score,
            model.Model,
            model.Digest,
            model.OllamaVersion,
            explainVersion,
            checkVersion,
            write.Temperature,
            write.Seed,
            write.ContextWindow,
            background.Text,
            checkUser,
            write.RawJson,
            check.RawJson,
            [
                new(answer.MainCause.Cause.ToString(), answer.MainCause.Confidence, IsMain: true),
                .. answer.OtherCauses.Select(c => new NewExplanationFactor(c.Cause.ToString(), c.Confidence, IsMain: false)),
            ],
            // AnswerRules checked every number is 1 to the count.
            answer.ArticleNumbers.Select(n => background.NumberedArticles[n - 1].Id).ToList());

        return (result, NewMoveEmbedding.Live(move.Id, facts.OccurredAt, moveText, embedModel, vector), move.Symbol);
    }

    /// <summary>Why the explanation needs a look before it is trusted, or null when it publishes (BR-13).</summary>
    private static string? Reason(ExplanationAnswer answer, CheckAnswer check, int passScore)
    {
        var reasons = new List<string>();

        if (answer.ArticleNumbers.Count < MinArticles)
        {
            reasons.Add($"only {answer.ArticleNumbers.Count} supporting articles");
        }

        var checkProblems = new List<string>();
        if (check.Score < passScore)
        {
            checkProblems.Add($"check score {check.Score} is below {passScore}");
        }
        if (check.GivesAdvice)
        {
            checkProblems.Add("the check found advice");
        }
        if (checkProblems.Count > 0)
        {
            reasons.Add($"{string.Join(" and ", checkProblems)}: {check.Reason}");
        }

        return reasons.Count == 0 ? null : string.Join("; ", reasons);
    }

    /// <summary>Ollama, the network or the database had a problem that may be gone next time.</summary>
    internal static bool IsTransient(Exception ex) => ex is
        OllamaAnswerException                      // the model's answer didn't fit
        or HttpRequestException                    // Ollama is down or unreachable
        or TimeoutRejectedException                // Polly's time-out: Ollama didn't start its reply in time
        or TaskCanceledException { InnerException: TimeoutException } // HttpClient's: the reply's body stalled (D-13)
        or BrokenCircuitException                  // Polly's breaker is open after repeated failures
        or DbUpdateException                       // the save
        or NpgsqlException { IsTransient: true };  // the database unreachable during the reads

    /// <summary>The row itself is wrong, so it fails at once (a missing move, say).</summary>
    private sealed class CannotExplainException(string message) : Exception(message);

    private async Task FailAsync(WaitingExplanation row, string reason, Exception? ex, CancellationToken ct)
    {
        await explanations.MarkFailedAsync(row.Id, reason, clock.GetUtcNow(), ct);

        var details = $"Explanation {row.Id} for move {row.MoveId} failed: {reason}";
        if (ex is null)
        {
            await logger.LogAsync(LogType.SystemLog, "ExplanationFailed", details, level: LogLevel.Error, ct: ct);
        }
        else
        {
            await logger.LogErrorAsync("ExplanationFailed", ex, details: details, logType: LogType.SystemLog, ct: ct);
        }
    }
}
