namespace Aurum.App.DTOs.Prices;

/// <summary>A tick to store. <c>IPriceTickRepository</c> turns it into a row (D-35).</summary>
/// <param name="ObservedAt">When the provider says the quote was valid.</param>
/// <param name="ReceivedAt">When the app received it.</param>
public sealed record NewPriceTick(
    string Symbol,
    DateTimeOffset ObservedAt,
    DateTimeOffset ReceivedAt,
    decimal Mid,
    decimal? Bid,
    decimal? Ask,
    string SourceCode);
