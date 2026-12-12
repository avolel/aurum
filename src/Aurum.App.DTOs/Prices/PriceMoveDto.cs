namespace Aurum.App.DTOs.Prices;

/// <summary>A stored move (D-32).</summary>
/// <param name="Direction">A <c>PriceEventDirection</c> value.</param>
public sealed record PriceMoveDto(
    long Id,
    string Symbol,
    string Direction,
    DateTimeOffset StartedAt,
    DateTimeOffset FirstEventAt,
    DateTimeOffset LastEventAt);
