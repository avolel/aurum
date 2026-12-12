using Aurum.App.DTOs.Explanations;
using Aurum.App.Infrastructure.Data.Entities.Explanations;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Explanations;

/// <summary>
/// Reads and writes <c>explanations</c>, <c>explanation_factors</c> and <c>explanation_sources</c>.
/// The <c>explanations</c> table is also the queue: a row waits until the worker saves its result
/// or marks it failed.
/// </summary>
public interface IExplanationRepository
{
    /// <summary>Queues the move's explanation, waiting for the AI model. Saved by the caller's unit of work.</summary>
    void AddWaiting(long moveId);

    /// <summary>The waiting row queued first, or null when the queue is empty.</summary>
    Task<WaitingExplanation?> GetOldestWaitingAsync(CancellationToken ct = default);

    /// <summary>
    /// Adds one to the row's attempts, at once, and returns the new count. Not left for a later save,
    /// so an attempt that crashes the process is still counted.
    /// </summary>
    /// <param name="now">The row's <c>UpdatedAt</c>: the update bypasses <c>ApplyAuditFields</c>.</param>
    Task<int> AddAttemptAsync(long id, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>
    /// Fills the row with the result and adds its factors and sources. Saved by the caller's unit of
    /// work, so the row leaves Waiting in the same transaction that saves the rest.
    /// </summary>
    /// <param name="now">The row's <c>FinishedAt</c>.</param>
    Task SaveResultAsync(long id, NewExplanationResult result, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Marks the row Failed with the reason, at once.</summary>
    /// <param name="now">The row's <c>FinishedAt</c> and <c>UpdatedAt</c>.</param>
    Task MarkFailedAsync(long id, string reason, DateTimeOffset now, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class ExplanationRepository(AurumDbContext db) : IExplanationRepository
{
    public void AddWaiting(long moveId) => db.Explanations.Add(new Explanation { MoveId = moveId });

    public Task<WaitingExplanation?> GetOldestWaitingAsync(CancellationToken ct = default) =>
        db.Explanations.AsNoTracking()
            .Where(x => x.Status == ExplanationStatus.Waiting)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)   // Id breaks a tie between rows queued in one save
            .Select(x => new WaitingExplanation(x.Id, x.MoveId, x.Attempts, x.CreatedAt))
            .FirstOrDefaultAsync(ct);

    public async Task<int> AddAttemptAsync(long id, DateTimeOffset now, CancellationToken ct = default)
    {
        // Raise and read back in one statement. ToListAsync, not SingleAsync: SingleAsync would wrap
        // the UPDATE in a SELECT, which Postgres refuses.
        var counts = await db.Database.SqlQuery<int>($"""
            UPDATE explanations SET "Attempts" = "Attempts" + 1, "UpdatedAt" = {now}
             WHERE "Id" = {id}
            RETURNING "Attempts" AS "Value"
            """).ToListAsync(ct);

        return counts.Single();
    }

    public async Task SaveResultAsync(
        long id, NewExplanationResult result, DateTimeOffset now, CancellationToken ct = default)
    {
        var row = await db.Explanations.SingleAsync(x => x.Id == id, ct);

        row.Status = result.Status;
        row.Reason = result.Reason;
        row.Summary = result.Summary;
        row.Confidence = result.Confidence;
        row.CheckScore = result.CheckScore;
        row.Model = result.Model;
        row.ModelDigest = result.ModelDigest;
        row.OllamaVersion = result.OllamaVersion;
        row.ExplainPromptVersion = result.ExplainPromptVersion;
        row.CheckPromptVersion = result.CheckPromptVersion;
        row.Temperature = result.Temperature;
        row.Seed = result.Seed;
        row.ContextWindow = result.ContextWindow;
        row.WritePrompt = result.WritePrompt;
        row.CheckPrompt = result.CheckPrompt;
        row.WriteAnswerJson = result.WriteAnswerJson;
        row.CheckAnswerJson = result.CheckAnswerJson;
        row.FinishedAt = now;

        db.ExplanationFactors.AddRange(result.Factors.Select(f => new ExplanationFactor
        {
            ExplanationId = id,
            Cause = f.Cause,
            Confidence = f.Confidence,
            IsMain = f.IsMain,
        }));

        db.ExplanationSources.AddRange(result.SourceArticleIds.Select((articleId, i) => new ExplanationSource
        {
            ExplanationId = id,
            NewsArticleId = articleId,
            Position = i + 1,
        }));
    }

    public Task MarkFailedAsync(long id, string reason, DateTimeOffset now, CancellationToken ct = default) =>
        db.Explanations
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, ExplanationStatus.Failed)
                .SetProperty(x => x.Reason, reason)
                .SetProperty(x => x.FinishedAt, now)
                .SetProperty(x => x.UpdatedAt, now), ct);
}
