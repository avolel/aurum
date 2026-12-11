using System.Globalization;
using Aurum.App.Infrastructure.Pricing.Macro;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.App.Application.PastMoves;

/// <summary>
/// The one way a move becomes text for embedding. Seed and live moves both go through here, so a
/// search compares the moves, not two ways of wording them (D-33).
/// </summary>
/// <remarks>
/// No news and no Fed decisions: seed moves can't have them (findings 10, D-28), so a live move that
/// named them would look unlike every seed move.
/// </remarks>
public static class MoveText
{
    /// <summary>nomic-embed-text's task label for comparing like with like. Search text uses it too.</summary>
    public const string Prefix = "clustering: ";

    // The order they are named in.
    private static readonly (FredSeries Series, string Name)[] Releases =
    [
        (FredSeries.Cpi, "consumer prices (CPI)"),
        (FredSeries.CoreCpi, "core consumer prices"),
        (FredSeries.Pce, "personal spending prices (PCE)"),
        (FredSeries.NonfarmPayrolls, "payrolls"),
        (FredSeries.UnemploymentRate, "unemployment rate"),
    ];

    private static readonly (FredSeries Series, string Name, string Unit)[] DailyFigures =
    [
        (FredSeries.Treasury10Y, "10-year yield", "%"),
        (FredSeries.Treasury2Y, "2-year yield", "%"),
        (FredSeries.Vix, "VIX", ""),
        (FredSeries.DollarIndex, "dollar index", ""),
    ];

    public static string Describe(MoveFacts facts)
    {
        var verb = facts.Direction == PriceEventDirection.Down ? "fell" : "rose";
        var parts = new List<string>
        {
            $"{Prefix}Gold {verb} {Number(facts.Percent)}% {LengthWords(facts.Length)}.",
            $"Size: {SizeBand(facts.Percent)}.",
        };

        var moveDay = NewYorkTime.Day(facts.OccurredAt);
        var released = Releases
            .Where(r => facts.Figures.Any(f => f.Code == r.Series.Code
                && f.ReleasedAt is { } at && at <= facts.OccurredAt && NewYorkTime.Day(at) == moveDay))
            .Select(r => r.Name)
            .ToList();
        if (released.Count > 0)
        {
            parts.Add($"Released the same day before the move: {string.Join(", ", released)}.");
        }

        var daily = DailyFigures
            .Select(d => (d.Name, d.Unit, Figure: facts.Figures.FirstOrDefault(f => f.Code == d.Series.Code)))
            .Where(d => d.Figure is not null)
            .Select(d => $"{d.Name} {Number(d.Figure!.Value)}{d.Unit}")
            .ToList();
        if (daily.Count > 0)
        {
            parts.Add($"Latest daily figures: {string.Join(", ", daily)}.");
        }

        return string.Join(" ", parts);
    }

    /// <summary>Words, because embedding models compare numbers badly. Lower edge inclusive.</summary>
    private static string SizeBand(decimal percent) => percent switch
    {
        < 0.5m => "small",
        < 1m => "medium",
        < 2m => "big",
        < 3m => "large",
        < 5m => "very large",
        _ => "extreme",
    };

    // A live move is at most a couple of hours unless a 1d window made it; seed moves are one day.
    private static string LengthWords(TimeSpan length) =>
        length <= TimeSpan.FromHours(1) ? "within an hour"
        : length < TimeSpan.FromHours(12) ? "over a few hours"
        : "over one day";

    // Invariant, so a German culture never writes 2,4.
    private static string Number(decimal value) =>
        Math.Round(value, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture);
}
