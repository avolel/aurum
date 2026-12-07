using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Data.Entities.Explanations;
using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Aurum.App.Infrastructure.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Pricing.Deltas;

/// <summary>
/// Groups saved events into price moves, so a move gets one explanation (D-32).
/// </summary>
/// <remarks>
/// Measured on price time (WindowEndedAt), never the clock, so a replay gives the same moves.
/// </remarks>
internal static class PriceMoveGrouping
{
    /// <summary>
    /// True when the event has the move's symbol and direction, ends within MoveJoinGap of the move's
    /// last event, and within MoveMaxLength of its first event (not StartedAt).
    /// </summary>
    /// <remarks>
    /// Pure: no clock, no database. WindowStartedAt is ignored on purpose: a 1d window overlaps
    /// almost any move from today.
    /// </remarks>
    public static bool Joins(PriceMove priceMove, PriceEvent priceEvent, SignificanceOptions options) =>
        priceMove.Symbol == priceEvent.Symbol
        && priceMove.Direction == priceEvent.Direction
        && priceEvent.WindowEndedAt - priceMove.LastEventAt <= options.MoveJoinGap
        && priceEvent.WindowEndedAt - priceMove.FirstEventAt <= options.MoveMaxLength;

    /// <summary>
    /// Joins the saved event to the newest move of its symbol and direction, or opens a new move and
    /// queues its explanation. Sets the event row's MoveId. Returns the move's Id.
    /// </summary>
    /// <remarks>
    /// Its three writes run in one transaction, so a failure never leaves a move without its
    /// explanation. If the caller already has one open, this joins it instead.
    /// <paramref name="now"/> is only the event row's UpdatedAt: that update bypasses ApplyAuditFields.
    /// </remarks>
    public static Task<long> AttachAsync(
        AurumDbContext db,
        long eventId,
        PriceEvent e,
        SignificanceOptions options,
        DateTimeOffset now,
        CancellationToken ct) =>
        // Built here, not injected: it must wrap this same context, and this class is static.
        new UnitOfWork(db).ExecuteInTransactionAsync(async token =>
        {
            // Tracked, not AsNoTracking: the join below updates it.
            var priceMove = await db.PriceMoves
                .Where(m => m.Symbol == e.Symbol && m.Direction == e.Direction)
                .OrderByDescending(m => m.FirstEventAt)
                .FirstOrDefaultAsync(token);

            if (priceMove is null || !Joins(priceMove, e, options))
            {
                priceMove = new PriceMove
                {
                    Symbol = e.Symbol,
                    Direction = e.Direction,
                    StartedAt = e.WindowStartedAt,
                    FirstEventAt = e.WindowEndedAt,
                    LastEventAt = e.WindowEndedAt,
                };
                db.PriceMoves.Add(priceMove);

                // Explanation has no navigation to PriceMove, so the move needs its Id first.
                await db.SaveChangesAsync(token);
                db.Explanations.Add(new Explanation { MoveId = priceMove.Id });
            }
            else
            {
                // Never backwards: a replayed event can end before the move's last one.
                if (e.WindowEndedAt > priceMove.LastEventAt)
                {
                    priceMove.LastEventAt = e.WindowEndedAt;
                }

                if (e.WindowStartedAt < priceMove.StartedAt)
                {
                    priceMove.StartedAt = e.WindowStartedAt;
                }
            }

            await db.SaveChangesAsync(token);

            await db.PriceEvents
                .Where(x => x.Id == eventId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.MoveId, priceMove.Id)
                    .SetProperty(x => x.UpdatedAt, now), token);

            return priceMove.Id;
        }, ct);
}
