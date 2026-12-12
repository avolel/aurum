namespace Aurum.App.DTOs.Prices;

/// <summary>A move opened by its first event (D-32).</summary>
/// <param name="Direction">A <c>PriceEventDirection</c> value.</param>
public sealed record NewPriceMove(
    string Symbol,
    string Direction,
    DateTimeOffset StartedAt,
    DateTimeOffset FirstEventAt,
    DateTimeOffset LastEventAt);
