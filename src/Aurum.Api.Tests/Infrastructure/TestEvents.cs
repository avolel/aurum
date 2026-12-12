using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>Gold events for tests that need a whole one. Only the window, end time, direction and size vary.</summary>
internal static class TestEvents
{
    private const decimal StartMid = 4_000m;

    /// <param name="percent">The move's size; its sign follows <paramref name="direction"/>.</param>
    public static NewPriceEvent Gold(
        DeltaWindow window, DateTimeOffset endedAt, string direction = PriceEventDirection.Up,
        decimal percent = 0.5m, decimal? volatility = 0.1m)
    {
        var signed = direction == PriceEventDirection.Up ? percent : -percent;
        var endMid = StartMid * (1 + signed / 100m);
        return new NewPriceEvent(
            Symbol: SupportedSymbol.Gold,
            DetectedAt: endedAt,
            WindowCode: window.Code,
            WindowStartedAt: endedAt - window.Length,
            WindowEndedAt: endedAt,
            Direction: direction,
            StartMid: StartMid,
            EndMid: endMid,
            DeltaAbsolute: endMid - StartMid,
            DeltaPercent: signed,
            VelocityPercentPerMinute: signed / (decimal)window.Length.TotalMinutes,
            Volatility: volatility,
            SampleCount: 6,
            SourceCode: ApiNinjasSource.SourceCode,
            BaselineSourceCode: ApiNinjasSource.SourceCode,
            IsCrossSource: false,
            ThresholdProfile: "test-v1",
            TriggeredRule: "magnitude >= 0.25%");
    }

    /// <summary>The same event as a stored one reads back.</summary>
    public static PriceEventDto Stored(NewPriceEvent e) => new(
        e.Symbol, e.DetectedAt, e.WindowCode, e.WindowStartedAt, e.WindowEndedAt, e.Direction,
        e.StartMid, e.EndMid, e.DeltaAbsolute, e.DeltaPercent, e.VelocityPercentPerMinute,
        e.Volatility, e.SampleCount, e.SourceCode, e.BaselineSourceCode, e.IsCrossSource,
        e.ThresholdProfile, e.TriggeredRule);
}
