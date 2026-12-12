using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Aurum.App.SharedKernel.Common;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Prices;

/// <summary>Reads and writes <c>price_ticks</c>.</summary>
public interface IPriceTickRepository
{
    /// <summary>Saved by the caller's unit of work.</summary>
    void AddRange(params NewPriceTick[] ticks);

    /// <summary>
    /// Up to <paramref name="take"/> ticks for <paramref name="symbol"/> with
    /// <c>from &lt;= ObservedAt &lt; to</c>, oldest first by <c>(ObservedAt, Id)</c>, strictly after
    /// <paramref name="after"/> when it is given. Each comes with its <c>Id</c>, which the caller
    /// needs to build the next cursor.
    /// </summary>
    Task<List<(long Id, PriceTickDto Tick)>> GetPageAsync(
        string symbol, DateTimeOffset from, DateTimeOffset to, Cursor? after, int take,
        CancellationToken ct = default);

    /// <summary>The newest tick for <paramref name="symbol"/>, or null when none is stored.</summary>
    Task<PriceTickDto?> GetLatestAsync(string symbol, CancellationToken ct = default);

    /// <summary>
    /// The newest <paramref name="take"/> ticks for <paramref name="symbol"/> observed at or after
    /// <paramref name="since"/>, returned oldest first.
    /// </summary>
    Task<List<PriceTickDto>> GetRecentAsync(string symbol, DateTimeOffset since, int take, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class PriceTickRepository(AurumDbContext db) : IPriceTickRepository
{
    public void AddRange(params NewPriceTick[] ticks) =>
        db.PriceTicks.AddRange(ticks.Select(t => new PriceTick
        {
            Symbol = t.Symbol,
            ObservedAt = t.ObservedAt,
            ReceivedAt = t.ReceivedAt,
            Mid = t.Mid,
            Bid = t.Bid,
            Ask = t.Ask,
            SourceCode = t.SourceCode,
        }));

    public async Task<List<(long Id, PriceTickDto Tick)>> GetPageAsync(
        string symbol, DateTimeOffset from, DateTimeOffset to, Cursor? after, int take,
        CancellationToken ct = default)
    {
        var ticks = db.PriceTicks.AsNoTracking()
            .Where(t => t.Symbol == symbol && t.ObservedAt >= from && t.ObservedAt < to);

        if (after is { } a)
        {
            // (ObservedAt, Id) > (a.Time, a.Id), written out: EF Core can't translate tuples.
            ticks = ticks.Where(t => t.ObservedAt > a.Time || (t.ObservedAt == a.Time && t.Id > a.Id));
        }

        var rows = await ticks
            .OrderBy(t => t.ObservedAt).ThenBy(t => t.Id)
            .Take(take)
            .Select(t => new { t.Id, Tick = new PriceTickDto(t.ObservedAt, t.ReceivedAt, t.Mid, t.Bid, t.Ask, t.SourceCode) })
            .ToListAsync(ct);

        return rows.Select(r => (r.Id, r.Tick)).ToList();
    }

    // Served by the (Symbol, ObservedAt DESC) index; one row.
    public Task<PriceTickDto?> GetLatestAsync(string symbol, CancellationToken ct = default) =>
        db.PriceTicks.AsNoTracking()
            .Where(t => t.Symbol == symbol)
            .OrderByDescending(t => t.ObservedAt)
            .Select(t => new PriceTickDto(t.ObservedAt, t.ReceivedAt, t.Mid, t.Bid, t.Ask, t.SourceCode))
            .FirstOrDefaultAsync(ct);

    public async Task<List<PriceTickDto>> GetRecentAsync(
        string symbol, DateTimeOffset since, int take, CancellationToken ct = default)
    {
        // Newest first so the LIMIT keeps the newest rows; flipped into time order below.
        var rows = await db.PriceTicks.AsNoTracking()
            .Where(t => t.Symbol == symbol && t.ObservedAt >= since)
            .OrderByDescending(t => t.ObservedAt)
            .Take(take)
            .Select(t => new PriceTickDto(t.ObservedAt, t.ReceivedAt, t.Mid, t.Bid, t.Ask, t.SourceCode))
            .ToListAsync(ct);

        rows.Reverse();
        return rows;
    }
}
