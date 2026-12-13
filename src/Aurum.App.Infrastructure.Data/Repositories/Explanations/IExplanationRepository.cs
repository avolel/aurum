using Aurum.App.DTOs.Explanations;
using Aurum.App.Infrastructure.Data.Entities.Explanations;
using Aurum.App.SharedKernel.Common;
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

    /// <summary>Every waiting row, queued first at the front.</summary>
    Task<List<WaitingExplanation>> GetWaitingAsync(CancellationToken ct = default);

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

    /// <summary>
    /// Up to <paramref name="take"/> explanations of <paramref name="symbol"/>'s moves, newest first by
    /// <c>(CreatedAt, Id)</c>, strictly before <paramref name="before"/> when it is given.
    /// </summary>
    /// <param name="status">Only this <see cref="ExplanationStatus"/>; null for all.</param>
    Task<List<ExplanationListItemDto>> GetPageAsync(
        string symbol, string? status, Cursor? before, int take, CancellationToken ct = default);

    /// <summary>The explanation, or null when there is no such Id.</summary>
    /// <param name="withSources">
    /// False leaves <c>Sources</c> empty and skips the <c>news_articles</c> read. <c>SourceCount</c>
    /// is filled either way.
    /// </param>
    Task<ExplanationDto?> GetByIdAsync(long id, bool withSources, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class ExplanationRepository(AurumDbContext db) : IExplanationRepository
{
    public void AddWaiting(long moveId) => db.Explanations.Add(new Explanation { MoveId = moveId });

    public Task<List<WaitingExplanation>> GetWaitingAsync(CancellationToken ct = default) =>
        db.Explanations.AsNoTracking()
            .Where(x => x.Status == ExplanationStatus.Waiting)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)   // Id breaks a tie between rows queued in one save
            .Select(x => new WaitingExplanation(x.Id, x.MoveId, x.Attempts, x.CreatedAt))
            .ToListAsync(ct);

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

    public Task<List<ExplanationListItemDto>> GetPageAsync(
        string symbol, string? status, Cursor? before, int take, CancellationToken ct = default)
    {
        var rows =
            from x in db.Explanations.AsNoTracking()
            join m in db.PriceMoves.AsNoTracking() on x.MoveId equals m.Id
            where m.Symbol == symbol
            select new { x, m };

        if (status is not null)
        {
            rows = rows.Where(r => r.x.Status == status);
        }

        if (before is { } b)
        {
            // (CreatedAt, Id) < (b.Time, b.Id), written out: EF Core can't translate tuples.
            rows = rows.Where(r => r.x.CreatedAt < b.Time || (r.x.CreatedAt == b.Time && r.x.Id < b.Id));
        }

        return rows
            .OrderByDescending(r => r.x.CreatedAt).ThenByDescending(r => r.x.Id)
            .Take(take)
            .Select(r => new ExplanationListItemDto(
                r.x.Id, r.m.Symbol, r.m.Direction, r.m.StartedAt, r.m.LastEventAt,
                // A fall's largest move is its most negative one.
                r.m.Direction == PriceEventDirection.Up
                    ? db.PriceEvents.Where(e => e.MoveId == r.m.Id).Max(e => (decimal?)e.DeltaPercent)
                    : db.PriceEvents.Where(e => e.MoveId == r.m.Id).Min(e => (decimal?)e.DeltaPercent),
                r.x.Status, r.x.Reason,
                db.ExplanationFactors.Where(f => f.ExplanationId == r.x.Id && f.IsMain).Select(f => f.Cause).FirstOrDefault(),
                r.x.Confidence, r.x.CheckScore, r.x.Summary, r.x.CreatedAt, r.x.FinishedAt))
            .ToListAsync(ct);
    }

    public async Task<ExplanationDto?> GetByIdAsync(long id, bool withSources, CancellationToken ct = default)
    {
        var dto = await (
            from x in db.Explanations.AsNoTracking()
            join m in db.PriceMoves.AsNoTracking() on x.MoveId equals m.Id
            where x.Id == id
            select new ExplanationDto(
                x.Id, m.Symbol, m.Direction, m.StartedAt, m.LastEventAt,
                m.Direction == PriceEventDirection.Up
                    ? db.PriceEvents.Where(e => e.MoveId == m.Id).Max(e => (decimal?)e.DeltaPercent)
                    : db.PriceEvents.Where(e => e.MoveId == m.Id).Min(e => (decimal?)e.DeltaPercent),
                x.Status, x.Reason,
                db.ExplanationFactors.Where(f => f.ExplanationId == x.Id && f.IsMain).Select(f => f.Cause).FirstOrDefault(),
                x.Confidence, x.CheckScore, x.Summary, x.CreatedAt, x.FinishedAt,
                x.Attempts, x.Model, x.ModelDigest, x.OllamaVersion, x.ExplainPromptVersion, x.CheckPromptVersion,
                x.Temperature, x.Seed, x.ContextWindow,
                db.ExplanationSources.Count(s => s.ExplanationId == x.Id),
                new List<ExplanationFactorDto>(),
                new List<ExplanationSourceDto>()))
            .SingleOrDefaultAsync(ct);

        if (dto is null)
        {
            return null;
        }

        var factors = await db.ExplanationFactors.AsNoTracking()
            .Where(f => f.ExplanationId == id)
            .OrderByDescending(f => f.IsMain).ThenByDescending(f => f.Confidence).ThenBy(f => f.Id)
            .Select(f => new ExplanationFactorDto(f.Cause, f.Confidence, f.IsMain))
            .ToListAsync(ct);

        // Only an Admin sees the articles (D-29, D-37), so the join isn't run for anyone else.
        var sources = withSources
            ? await (
                from s in db.ExplanationSources.AsNoTracking()
                join a in db.NewsArticles.AsNoTracking() on s.NewsArticleId equals a.Id
                where s.ExplanationId == id
                orderby s.Position
                select new ExplanationSourceDto(s.Position, a.Title, a.Url, a.Source, a.PublishedAt))
                .ToListAsync(ct)
            : [];

        return dto with { Factors = factors, Sources = sources };
    }
}
