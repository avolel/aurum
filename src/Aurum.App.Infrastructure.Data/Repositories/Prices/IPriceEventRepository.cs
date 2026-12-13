using Aurum.App.DTOs.Prices;
using Aurum.App.SharedKernel.Common;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Prices;

/// <summary>Reads and writes <c>price_events</c>.</summary>
public interface IPriceEventRepository
{
    /// <summary>
    /// Up to <paramref name="take"/> events for <paramref name="symbol"/>, newest first by
    /// <c>(DetectedAt, Id)</c>, strictly before <paramref name="before"/> when it is given. Each
    /// comes with its <c>Id</c>, which the caller needs to build the next cursor.
    /// </summary>
    /// <param name="windowCode">Only this window; null for all.</param>
    /// <param name="minPercent">Only moves at least this size, rises and falls alike; null for all.</param>
    Task<List<(long Id, PriceEventDto Event)>> GetPageAsync(
        string symbol, string? windowCode, decimal? minPercent, Cursor? before, int take,
        CancellationToken ct = default);

    /// <summary>
    /// Saves the event at once unless the same symbol and window already has one whose
    /// <c>WindowEndedAt</c> is within <paramref name="cooldown"/> of this one's (D-18). Returns the new
    /// row's Id, or null when the waiting period or the unique rule held it back.
    /// </summary>
    /// <remarks>
    /// The waiting period is checked in the database so it survives a restart; an in-memory "last
    /// emitted" time would let the first poll after a restart repeat the event. It is measured on
    /// <c>WindowEndedAt</c> (price time), not the wall clock, so replaying the same prices gives the
    /// same events. <c>ON CONFLICT</c> stays as the safety net for an exact repeat.
    /// </remarks>
    /// <param name="now">The row's <c>CreatedAt</c> and <c>UpdatedAt</c>: raw SQL bypasses <c>ApplyAuditFields</c>.</param>
    Task<long?> InsertUnlessRecentAsync(NewPriceEvent e, TimeSpan cooldown, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>The move's events, oldest first by <c>DetectedAt</c>.</summary>
    Task<List<PriceEventDto>> GetByMoveAsync(long moveId, CancellationToken ct = default);

    /// <summary>Points the event at its move, at once.</summary>
    /// <param name="now">The row's <c>UpdatedAt</c>.</param>
    Task SetMoveIdAsync(long eventId, long moveId, DateTimeOffset now, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class PriceEventRepository(AurumDbContext db) : IPriceEventRepository
{
    public async Task<List<(long Id, PriceEventDto Event)>> GetPageAsync(
        string symbol, string? windowCode, decimal? minPercent, Cursor? before, int take,
        CancellationToken ct = default)
    {
        var events = db.PriceEvents.AsNoTracking().Where(e => e.Symbol == symbol);

        if (windowCode is not null)
        {
            events = events.Where(e => e.WindowCode == windowCode);
        }

        if (minPercent is { } min)
        {
            // EF translates Math.Abs to abs().
            events = events.Where(e => Math.Abs(e.DeltaPercent) >= min);
        }

        if (before is { } b)
        {
            // (DetectedAt, Id) < (b.Time, b.Id), written out: EF Core can't translate tuples.
            events = events.Where(e => e.DetectedAt < b.Time || (e.DetectedAt == b.Time && e.Id < b.Id));
        }

        var rows = await events
            .OrderByDescending(e => e.DetectedAt).ThenByDescending(e => e.Id)
            .Take(take)
            .Select(e => new
            {
                e.Id,
                Event = new PriceEventDto(
                    e.Symbol, e.DetectedAt, e.WindowCode, e.WindowStartedAt, e.WindowEndedAt, e.Direction,
                    e.StartMid, e.EndMid, e.DeltaAbsolute, e.DeltaPercent, e.VelocityPercentPerMinute,
                    e.Volatility, e.SampleCount, e.SourceCode, e.BaselineSourceCode, e.IsCrossSource,
                    e.ThresholdProfile, e.TriggeredRule),
            })
            .ToListAsync(ct);

        return rows.Select(r => (r.Id, r.Event)).ToList();
    }

    public async Task<long?> InsertUnlessRecentAsync(
        NewPriceEvent e, TimeSpan cooldown, DateTimeOffset now, CancellationToken ct = default)
    {
        var quietUntilAfter = e.WindowEndedAt - cooldown;

        // CAST on Volatility: a null parameter carries no type, and Postgres reads an untyped value
        // in a SELECT list as text, which a numeric column refuses.
        // ToListAsync, not SingleOrDefaultAsync: EF would wrap the SQL in a subquery to add a LIMIT,
        // and Postgres refuses an INSERT inside a subquery.
        var ids = await db.Database.SqlQuery<long>($"""
            INSERT INTO price_events
                ("Symbol", "DetectedAt", "WindowCode", "WindowStartedAt", "WindowEndedAt", "Direction",
                 "StartMid", "EndMid", "DeltaAbsolute", "DeltaPercent", "VelocityPercentPerMinute",
                 "Volatility", "SampleCount", "SourceCode", "BaselineSourceCode", "IsCrossSource",
                 "ThresholdProfile", "TriggeredRule", "CreatedAt", "UpdatedAt")
            SELECT {e.Symbol}, {e.DetectedAt}, {e.WindowCode}, {e.WindowStartedAt}, {e.WindowEndedAt}, {e.Direction},
                   {e.StartMid}, {e.EndMid}, {e.DeltaAbsolute}, {e.DeltaPercent}, {e.VelocityPercentPerMinute},
                   CAST({e.Volatility} AS numeric), {e.SampleCount}, {e.SourceCode}, {e.BaselineSourceCode}, {e.IsCrossSource},
                   {e.ThresholdProfile}, {e.TriggeredRule}, {now}, {now}
            WHERE NOT EXISTS (
                SELECT 1 FROM price_events
                 WHERE "Symbol" = {e.Symbol} AND "WindowCode" = {e.WindowCode}
                   AND "WindowEndedAt" > {quietUntilAfter})
            ON CONFLICT ("Symbol", "WindowCode", "WindowEndedAt") DO NOTHING
            RETURNING "Id" AS "Value"
            """).ToListAsync(ct);

        return ids.Count == 0 ? null : ids[0];
    }

    public Task<List<PriceEventDto>> GetByMoveAsync(long moveId, CancellationToken ct = default) =>
        db.PriceEvents.AsNoTracking()
            .Where(e => e.MoveId == moveId)
            .OrderBy(e => e.DetectedAt).ThenBy(e => e.Id)
            .Select(e => new PriceEventDto(
                e.Symbol, e.DetectedAt, e.WindowCode, e.WindowStartedAt, e.WindowEndedAt, e.Direction,
                e.StartMid, e.EndMid, e.DeltaAbsolute, e.DeltaPercent, e.VelocityPercentPerMinute,
                e.Volatility, e.SampleCount, e.SourceCode, e.BaselineSourceCode, e.IsCrossSource,
                e.ThresholdProfile, e.TriggeredRule))
            .ToListAsync(ct);

    public Task SetMoveIdAsync(long eventId, long moveId, DateTimeOffset now, CancellationToken ct = default) =>
        db.PriceEvents
            .Where(x => x.Id == eventId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.MoveId, moveId)
                .SetProperty(x => x.UpdatedAt, now), ct);
}
