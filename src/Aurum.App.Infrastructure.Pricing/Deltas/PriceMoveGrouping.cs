using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Prices;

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
    public static bool Joins(PriceMoveDto priceMove, NewPriceEvent priceEvent, SignificanceOptions options) =>
        priceMove.Symbol == priceEvent.Symbol
        && priceMove.Direction == priceEvent.Direction
        && priceEvent.WindowEndedAt - priceMove.LastEventAt <= options.MoveJoinGap
        && priceEvent.WindowEndedAt - priceMove.FirstEventAt <= options.MoveMaxLength;

    /// <summary>
    /// Joins the saved event to the newest move of its symbol and direction, or opens a new move and
    /// queues its explanation. Sets the event row's MoveId. Returns the move's Id.
    /// </summary>
    /// <remarks>
    /// Its writes run in one transaction, so a failure never leaves a move without its explanation.
    /// If the caller already has one open, this joins it instead. The repositories and
    /// <paramref name="unitOfWork"/> must come from one scope, so they share one context and so one
    /// transaction. <paramref name="now"/> is the <c>UpdatedAt</c> of the rows updated directly.
    /// </remarks>
    public static Task<long> AttachAsync(
        IPriceMoveRepository moves,
        IExplanationRepository explanations,
        IPriceEventRepository events,
        IUnitOfWork unitOfWork,
        long eventId,
        NewPriceEvent e,
        SignificanceOptions options,
        DateTimeOffset now,
        CancellationToken ct) =>
        unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var priceMove = await moves.GetNewestAsync(e.Symbol, e.Direction, token);
            long moveId;

            if (priceMove is null || !Joins(priceMove, e, options))
            {
                moveId = await moves.AddAsync(
                    new NewPriceMove(e.Symbol, e.Direction, e.WindowStartedAt, e.WindowEndedAt, e.WindowEndedAt), token);
                explanations.AddWaiting(moveId);
                await unitOfWork.SaveChangesAsync(token);
            }
            else
            {
                moveId = priceMove.Id;

                // Never backwards: a replayed event can end before the move's last one.
                var lastEventAt = e.WindowEndedAt > priceMove.LastEventAt ? e.WindowEndedAt : priceMove.LastEventAt;
                var startedAt = e.WindowStartedAt < priceMove.StartedAt ? e.WindowStartedAt : priceMove.StartedAt;

                if (lastEventAt != priceMove.LastEventAt || startedAt != priceMove.StartedAt)
                {
                    await moves.ExtendMoveAsync(moveId, startedAt, lastEventAt, now, token);
                }
            }

            await events.SetMoveIdAsync(eventId, moveId, now, token);
            return moveId;
        }, ct);
}
