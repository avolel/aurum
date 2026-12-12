using System.Globalization;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.PastMoves;
using Aurum.App.DTOs.Macro;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Macro;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Modules.PastMoves;

/// <summary>Pure: no clock, no database. The text rules of D-33.</summary>
public class MoveTextTests
{
    private static readonly DateOnly Day = new(2013, 4, 15);
    private static readonly DateTimeOffset Close = MoveFacts.DailyCloseAt(Day); // 21:00Z, EDT

    private static MacroFigureDto Release(FredSeries series, DateTimeOffset releasedAt) =>
        new(series.Code, series.Title, series.Units, 230.1m, new DateOnly(2013, 3, 1), releasedAt, AgeDays: 0);

    private static MacroFigureDto Market(FredSeries series, decimal value) =>
        new(series.Code, series.Title, series.Units, value, Day.AddDays(-1), null, AgeDays: 1);

    private static readonly IReadOnlyList<MacroFigureDto> Figures =
    [
        Release(FredSeries.Cpi, Close.AddHours(-8)),
        Market(FredSeries.Treasury10Y, 1.72m),
        Market(FredSeries.Treasury2Y, 0.24m),
        Market(FredSeries.DollarIndex, 95.04m),
        Market(FredSeries.Vix, 17.27m),
    ];

    private static MoveFacts Facts(decimal percent, IReadOnlyList<MacroFigureDto>? figures = null) =>
        new(PriceEventDirection.Down, percent, TimeSpan.FromDays(1), Close, figures ?? []);

    [Fact]
    public void Seed_and_live_moves_with_the_same_facts_give_the_same_text()
    {
        // 1,500 to 1,350 is a 10% fall.
        var seed = MoveFacts.FromDailyCloses(Day, 1_500m, 1_350m, Figures);

        var move = new PriceMoveDto(1, SupportedSymbol.Gold, PriceEventDirection.Down, Close, Close.AddDays(1), Close.AddDays(1));
        var events = new[] { 4m, 10m }
            .Select(percent => TestEvents.Stored(
                TestEvents.Gold(DeltaWindow.OneDay, Close.AddDays(1), PriceEventDirection.Down, percent)))
            .ToList();
        var live = MoveFacts.FromLiveMove(move, events, Figures);

        Assert.Equal(MoveText.Describe(seed), MoveText.Describe(live));
        Assert.Equal(
            "clustering: Gold fell 10.0% over one day. Size: extreme. "
            + "Released the same day before the move: consumer prices (CPI). "
            + "Latest daily figures: 10-year yield 1.7%, 2-year yield 0.2%, VIX 17.3, dollar index 95.0.",
            MoveText.Describe(seed));
    }

    [Theory]
    [InlineData("0.49", "small")]
    [InlineData("0.5", "medium")]
    [InlineData("0.99", "medium")]
    [InlineData("1", "big")]
    [InlineData("2", "large")]
    [InlineData("3", "very large")]
    [InlineData("4.99", "very large")]
    [InlineData("5", "extreme")]
    public void Size_bands_switch_at_their_edges(string percent, string band)
    {
        var text = MoveText.Describe(Facts(decimal.Parse(percent, CultureInfo.InvariantCulture)));

        Assert.Contains($"Size: {band}.", text);
    }

    [Fact]
    public void Only_releases_from_the_same_day_before_the_move_are_named()
    {
        IReadOnlyList<MacroFigureDto> figures =
        [
            Release(FredSeries.Cpi, Close.AddHours(-8)),             // same day, before: named
            Release(FredSeries.NonfarmPayrolls, Close.AddDays(-3)), // days before: not named
            Release(FredSeries.Pce, Close.AddMinutes(1)),           // after the move: not named
        ];

        var text = MoveText.Describe(Facts(2.4m, figures));

        Assert.Contains("Released the same day before the move: consumer prices (CPI).", text);
        Assert.DoesNotContain("payrolls", text);
        Assert.DoesNotContain("PCE", text);
    }

    [Fact]
    public void Text_starts_with_the_clustering_label()
    {
        Assert.StartsWith("clustering: Gold fell", MoveText.Describe(Facts(2.4m)));
    }

    [Fact]
    public void Numbers_use_a_dot_in_any_culture()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var text = MoveText.Describe(Facts(2.44m, Figures));

            Assert.Contains("2.4%", text);
            Assert.Contains("VIX 17.3", text);
            Assert.DoesNotContain("2,4", text);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
