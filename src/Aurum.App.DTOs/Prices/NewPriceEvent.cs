namespace Aurum.App.DTOs.Prices;

/// <summary>A classified event to store. <c>IPriceEventRepository</c> turns it into a row (D-35).</summary>
/// <param name="Direction">A <c>PriceEventDirection</c> value.</param>
/// <param name="TriggeredRule">The rule as it stood when the event was classified.</param>
public sealed record NewPriceEvent(
    string Symbol,
    DateTimeOffset DetectedAt,
    string WindowCode,
    DateTimeOffset WindowStartedAt,
    DateTimeOffset WindowEndedAt,
    string Direction,
    decimal StartMid,
    decimal EndMid,
    decimal DeltaAbsolute,
    decimal DeltaPercent,
    decimal VelocityPercentPerMinute,
    decimal? Volatility,
    int SampleCount,
    string SourceCode,
    string BaselineSourceCode,
    bool IsCrossSource,
    string ThresholdProfile,
    string TriggeredRule);
