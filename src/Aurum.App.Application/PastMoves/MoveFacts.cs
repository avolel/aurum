using Aurum.App.Application.Macro.DTOs;
using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Aurum.App.Infrastructure.Pricing.Macro;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.App.Application.PastMoves;

/// <summary>What <see cref="MoveText"/> needs to describe a move, built the same way for seed and live moves (D-33).</summary>
/// <param name="Direction">A <see cref="PriceEventDirection"/> value.</param>
/// <param name="Percent">The size of the move, always positive.</param>
/// <param name="OccurredAt">When the move began. Releases after it aren't named.</param>
/// <param name="Figures">The macro snapshot at <paramref name="OccurredAt"/> (<c>GetMacroSnapshotQuery</c>, D-27).</param>
public sealed record MoveFacts(
    string Direction,
    decimal Percent,
    TimeSpan Length,
    DateTimeOffset OccurredAt,
    IReadOnlyList<MacroFigureDto> Figures)
{
    /// <summary>
    /// A seed move's time: 17:00 New York, when the gold trading day ends. An assumption: Stooq
    /// doesn't say what time its close is.
    /// </summary>
    public static DateTimeOffset DailyCloseAt(DateOnly day) => NewYorkTime.At(day, new TimeOnly(17, 0));

    /// <summary>Signed close-to-close change in percent.</summary>
    public static decimal ChangePercent(decimal previousClose, decimal close) =>
        (close - previousClose) / previousClose * 100m;

    /// <summary>A seed move: one day, from the previous trading day's close to this one's.</summary>
    public static MoveFacts FromDailyCloses(
        DateOnly day, decimal previousClose, decimal close, IReadOnlyList<MacroFigureDto> figures)
    {
        var change = ChangePercent(previousClose, close);
        return new(
            change < 0 ? PriceEventDirection.Down : PriceEventDirection.Up,
            Math.Abs(change),
            TimeSpan.FromDays(1),
            DailyCloseAt(day),
            figures);
    }

    /// <summary>
    /// A live move. The size is its biggest event; the time is <c>StartedAt</c>, because the price
    /// services run about 15 minutes behind (finding 4).
    /// </summary>
    public static MoveFacts FromLiveMove(
        PriceMove move, IReadOnlyList<PriceEvent> events, IReadOnlyList<MacroFigureDto> figures) =>
        new(
            move.Direction,
            events.Max(e => Math.Abs(e.DeltaPercent)),
            move.LastEventAt - move.StartedAt,
            move.StartedAt,
            figures);
}
