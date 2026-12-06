using Aurum.App.Infrastructure.Data.Entities.Pricing;

namespace Aurum.App.Infrastructure.Pricing.Deltas;

/// <summary>
/// Decides which events belong to the same price move, so a move gets one explanation (D-32).
/// </summary>
/// <remarks>
/// Pure: no clock, no database. Measured on price time (WindowEndedAt) so a replay gives the same
/// moves. WindowStartedAt is ignored on purpose: a 1d window overlaps almost any move from today.
/// </remarks>
internal static class PriceMoveGrouping
{
    /// <summary>
    /// True when the event has the move's symbol and direction, ends within MoveJoinGap of the move's
    /// last event, and within MoveMaxLength of its first event (not StartedAt).
    /// </summary>
    public static bool Joins(PriceMove priceMove, PriceEvent priceEvent, SignificanceOptions options) =>
        priceMove.Symbol == priceEvent.Symbol && priceMove.Direction == priceEvent.Direction &&
        priceEvent.WindowEndedAt - priceMove.LastEventAt <= options.MoveJoinGap &&
        priceEvent.WindowEndedAt - priceMove.FirstEventAt <= options.MoveMaxLength;
}
