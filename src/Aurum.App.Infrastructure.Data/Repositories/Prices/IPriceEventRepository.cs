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
}
