using System.Globalization;
using Aurum.App.Application.PastMoves;
using Aurum.App.DTOs.Macro;
using Aurum.App.DTOs.News;
using Aurum.App.DTOs.PastMoves;
using Aurum.App.DTOs.Prices;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.App.Application.Explanations;

/// <summary>
/// Turns a move and what was read around it into the Write prompt's background. Pure: no clock, no
/// database. Characters stand in for the model's word-pieces (about 4 each), so the budget is an estimate.
/// </summary>
public static class BackgroundBuilder
{
    private static readonly TimeSpan NewsLookBack = TimeSpan.FromHours(8);
    private static readonly TimeSpan ReleasesLookBack = TimeSpan.FromHours(4);

    /// <summary>
    /// Counted from <c>StartedAt</c>, not the first event: the price services run behind (finding 4).
    /// A 1-day move's start is a day back, so its ranges are wide (D-32).
    /// </summary>
    public static BackgroundWindows Windows(PriceMoveDto move, DateTimeOffset detectedAt) =>
        new(move.StartedAt - NewsLookBack, move.StartedAt - ReleasesLookBack, detectedAt, move.StartedAt);

    /// <param name="similar">Nearest first, as <c>FindNearestAsync</c> returns them.</param>
    /// <param name="news">Newest first, as <c>GetPublishedBetweenAsync</c> returns them.</param>
    public static Background Build(
        PriceMoveDto move,
        IReadOnlyList<PriceEventDto> events,
        IReadOnlyList<MacroReleaseRow> releases,
        IReadOnlyList<MacroFigureRow> released,
        IReadOnlyList<MacroFigureDto> daily,
        IReadOnlyList<NearestMove> similar,
        IReadOnlyList<NewsArticleDto> news,
        int charBudget)
    {
        var moveText = Move(move, events);

        // Print order. Cutting runs the other way: news first, releases last (decision 5).
        var newsSection = new Section("news", "News in the window, numbered", "No articles.",
            news.Select((a, i) => Article(i + 1, a)).ToList());
        Section[] sections =
        [
            new("releases", "Releases and Fed decisions near the move", "None.", ReleaseLines(releases, released, move)),
            new("daily", "Latest daily figures when the move started", "None stored.", daily.Select(Daily).ToList()),
            new("similar", "Similar past moves", "None found.", similar.Select(Similar).ToList()),
            newsSection,
        ];

        // Each section loses its last item first: the oldest article, the farthest move.
        foreach (var section in sections.Reverse())
        {
            while (section.Items.Count > 0 && Render(moveText, sections).Length > charBudget)
            {
                section.Items.RemoveAt(section.Items.Count - 1);
            }
        }

        var cut = sections
            .Where(s => s.Items.Count < s.Total)
            .Select(s => $"{s.Key}: {s.Total - s.Items.Count} of {s.Total} cut")
            .ToList();

        return new Background(Render(moveText, sections), news.Take(newsSection.Items.Count).ToList(), cut);
    }

    private sealed record Section(string Key, string Title, string Empty, List<string> Items)
    {
        public int Total { get; } = Items.Count;
    }

    private static string Render(string moveText, IEnumerable<Section> sections) =>
        string.Join("\n\n", sections
            .Select(s => $"## {s.Title}\n{(s.Items.Count == 0 ? s.Empty : string.Join("\n", s.Items))}")
            .Prepend(moveText));

    private static string Move(PriceMoveDto move, IReadOnlyList<PriceEventDto> events)
    {
        var verb = move.Direction == PriceEventDirection.Down ? "fell" : "rose";
        var lines = events.Select(e =>
            $"- {e.WindowCode} window ending {Time(e.WindowEndedAt)}: {e.DeltaPercent.ToString("+0.00;-0.00", Inv)}% "
            + $"({Number(e.StartMid)} to {Number(e.EndMid)})");

        return $"## The move\nGold ({move.Symbol}) {verb}. It started at {Time(move.StartedAt)}; "
            + $"its first alert was at {Time(move.FirstEventAt)} and its last at {Time(move.LastEventAt)}.\n"
            + string.Join("\n", lines);
    }

    // Calendar rows and the figures that came out, in time order. Anything after the first alert is
    // dropped: the price had already moved, so it can't be the cause. A rule, not left to the prompt.
    private static List<string> ReleaseLines(
        IReadOnlyList<MacroReleaseRow> releases, IReadOnlyList<MacroFigureRow> released, PriceMoveDto move) =>
        releases.Select(r => (At: r.ScheduledAt,
                Text: $"{(r.ReleaseCode == MacroReleaseCodes.Fomc ? "Fed rate decision" : $"{r.ReleaseCode} release")} scheduled"))
            .Concat(released.Select(f => (At: f.ReleasedAt!.Value,
                Text: $"{f.Title} came out: {WithUnits(f.Value, f.Units)} for {f.ObservedOn:yyyy-MM}")))
            .Where(x => x.At <= move.FirstEventAt)
            .OrderBy(x => x.At)
            .Select(x => $"- {Time(x.At)}, {Placed(x.At, move)}: {x.Text}")
            .ToList();

    // Before the start: against the start. During the move: against both ends, so the model sees
    // a figure that came out mid-move and could have driven the rest of it.
    private static string Placed(DateTimeOffset at, PriceMoveDto move) =>
        at < move.StartedAt
            ? $"{Gap(move.StartedAt - at)} before the move started"
            : $"{Gap(at - move.StartedAt)} after the move started, {Gap(move.FirstEventAt - at)} before the first alert";

    private static string Daily(MacroFigureDto f) =>
        $"- {f.Title}: {WithUnits(f.Value, f.Units)}, for {f.ObservedOn:yyyy-MM-dd}, "
        + $"{f.AgeDays} {(f.AgeDays == 1 ? "day" : "days")} old";

    private static string Similar(NearestMove m) =>
        $"- {m.OccurredAt:yyyy-MM-dd}: {m.Text[(m.Text.StartsWith(MoveText.Prefix) ? MoveText.Prefix.Length : 0)..]}";

    private static string Article(int number, NewsArticleDto a) =>
        $"[{number}] {Time(a.PublishedAt)}, {a.Source}: {a.Title}" + (a.Extract is null ? "" : $"\n    {a.Extract}");

    private static string Gap(TimeSpan gap) =>
        gap < TimeSpan.FromHours(2)
            ? $"{(int)gap.TotalMinutes} min"
            : $"{gap.TotalHours.ToString("0.#", Inv)} h";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string Time(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", Inv);

    // Invariant, so a German culture never writes 2,4. Trailing zeros dropped.
    private static string Number(decimal value) => value.ToString("0.######", Inv);

    private static string WithUnits(decimal value, string? units) =>
        units is null ? Number(value) : $"{Number(value)} {units}";
}
