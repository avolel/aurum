using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Prices;

/// <summary>Reads and writes <c>price_moves</c> (D-32).</summary>
public interface IPriceMoveRepository
{
    /// <summary>The symbol and direction's move with the latest <c>FirstEventAt</c>, or null.</summary>
    Task<PriceMoveDto?> GetNewestAsync(string symbol, string direction, CancellationToken ct = default);

    /// <summary>The move, or null when there is no such Id.</summary>
    Task<PriceMoveDto?> GetAsync(long id, CancellationToken ct = default);

    /// <summary>
    /// Saves the move at once and returns its Id. Not left for the caller's save: the explanation
    /// row needs the Id, and has no navigation that would let EF fill it in.
    /// </summary>
    Task<long> AddAsync(NewPriceMove move, CancellationToken ct = default);

    /// <summary>Sets the move's start and last event, at once.</summary>
    /// <param name="now">The row's <c>UpdatedAt</c>: the update bypasses <c>ApplyAuditFields</c>.</param>
    Task ExtendMoveAsync(long id, DateTimeOffset startedAt, DateTimeOffset lastEventAt, DateTimeOffset now,
        CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class PriceMoveRepository(AurumDbContext db) : IPriceMoveRepository
{
    public Task<PriceMoveDto?> GetNewestAsync(string symbol, string direction, CancellationToken ct = default) =>
        db.PriceMoves.AsNoTracking()
            .Where(m => m.Symbol == symbol && m.Direction == direction)
            .OrderByDescending(m => m.FirstEventAt)
            .Select(m => new PriceMoveDto(m.Id, m.Symbol, m.Direction, m.StartedAt, m.FirstEventAt, m.LastEventAt))
            .FirstOrDefaultAsync(ct);

    public Task<PriceMoveDto?> GetAsync(long id, CancellationToken ct = default) =>
        db.PriceMoves.AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new PriceMoveDto(m.Id, m.Symbol, m.Direction, m.StartedAt, m.FirstEventAt, m.LastEventAt))
            .SingleOrDefaultAsync(ct);

    public async Task<long> AddAsync(NewPriceMove move, CancellationToken ct = default)
    {
        var row = new PriceMove
        {
            Symbol = move.Symbol,
            Direction = move.Direction,
            StartedAt = move.StartedAt,
            FirstEventAt = move.FirstEventAt,
            LastEventAt = move.LastEventAt,
        };
        db.PriceMoves.Add(row);
        await db.SaveChangesAsync(ct);
        return row.Id;
    }

    public Task ExtendMoveAsync(long id, DateTimeOffset startedAt, DateTimeOffset lastEventAt, DateTimeOffset now,
        CancellationToken ct = default) =>
        db.PriceMoves
            .Where(m => m.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.StartedAt, startedAt)
                .SetProperty(m => m.LastEventAt, lastEventAt)
                .SetProperty(m => m.UpdatedAt, now), ct);
}
