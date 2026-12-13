using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Explanations;
using Aurum.App.Application.PastMoves;
using Aurum.App.DTOs.Macro;
using Aurum.App.DTOs.News;
using Aurum.App.DTOs.PastMoves;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Modules.Explanations;

/// <summary>Pure: no clock, no database. Numbering, ages, windows and the cutting order (decisions 4 and 5).</summary>
public class BackgroundBuilderTests
{
    private const int NoLimit = int.MaxValue;

    private static readonly DateTimeOffset Start = new(2026, 7, 15, 13, 0, 0, TimeSpan.Zero);

    private static readonly PriceMoveDto Move =
        new(7, SupportedSymbol.Gold, PriceEventDirection.Up, Start, Start.AddMinutes(15), Start.AddMinutes(30));

    private static readonly PriceEventDto[] Events =
        [TestEvents.Stored(TestEvents.Gold(DeltaWindow.FifteenMinutes, Start.AddMinutes(15)))];

    // Newest first, as the repository returns them.
    private static readonly NewsArticleDto[] News = Enumerable.Range(1, 5)
        .Select(i => new NewsArticleDto(100 + i, "fxstreet", $"Story {i}", $"https://example.test/{i}", $"Extract {i}",
            Start.AddMinutes(-10 * i)))
        .ToArray();

    // Nearest first.
    private static readonly NearestMove[] Similar =
    [
        new() { OccurredAt = new(2013, 4, 15, 21, 0, 0, TimeSpan.Zero), Text = MoveText.Prefix + "Gold fell 10.0% over one day." },
        new() { OccurredAt = new(2020, 3, 9, 21, 0, 0, TimeSpan.Zero), Text = MoveText.Prefix + "Gold rose 2.1% over one day." },
    ];

    private static readonly MacroFigureDto[] Daily =
        [new("DGS10", "10-year yield", "Percent", 4.2m, new DateOnly(2026, 7, 12), null, AgeDays: 3)];

    private static Background Build(
        IReadOnlyList<NewsArticleDto> news, int budget,
        IReadOnlyList<NearestMove>? similar = null,
        IReadOnlyList<MacroReleaseRow>? releases = null,
        IReadOnlyList<MacroFigureRow>? released = null) =>
        BackgroundBuilder.Build(Move, Events, releases ?? [], released ?? [], Daily, similar ?? Similar, news, budget);

    [Fact]
    public void Articles_are_numbered_from_one()
    {
        var background = Build(News[..3], NoLimit);

        Assert.Equal(News[..3], background.NumberedArticles);
        Assert.Contains("[1] 2026-07-15 12:50 UTC, fxstreet: Story 1\n    Extract 1", background.Text);
        Assert.Contains("[3] 2026-07-15 12:30 UTC, fxstreet: Story 3", background.Text);
        Assert.Empty(background.Cut);
    }

    [Fact]
    public void News_is_cut_first_and_reported()
    {
        // Exactly the room the two newest articles need.
        var twoArticles = Build(News[..2], NoLimit);

        var background = Build(News, twoArticles.Text.Length);

        // The oldest three go. Everything else is untouched.
        Assert.Equal(twoArticles.Text, background.Text);
        Assert.Equal(News[..2], background.NumberedArticles);
        Assert.Equal(["news: 3 of 5 cut"], background.Cut);
    }

    [Fact]
    public void Similar_moves_are_cut_only_after_all_news()
    {
        var nearestOnly = Build([], NoLimit, similar: Similar[..1]);

        var background = Build(News, nearestOnly.Text.Length);

        Assert.Equal(nearestOnly.Text, background.Text);
        Assert.Contains("No articles.", background.Text);
        Assert.Empty(background.NumberedArticles);
        Assert.Equal(["similar: 1 of 2 cut", "news: 5 of 5 cut"], background.Cut);
    }

    [Fact]
    public void The_move_is_kept_over_budget()
    {
        var background = Build(News, budget: 10);

        Assert.StartsWith("## The move\nGold (XAUUSD) rose. It started at 2026-07-15 13:00 UTC", background.Text);
        // Releases had nothing to cut, so they aren't reported.
        Assert.Equal(["daily: 1 of 1 cut", "similar: 2 of 2 cut", "news: 5 of 5 cut"], background.Cut);
    }

    [Fact]
    public void Figures_carry_their_age()
    {
        var background = Build([], NoLimit,
            releases: [new("fomc", Start.AddMinutes(10))],
            released: [new("CPIAUCSL", "CPI", "Index", 322.5m, new DateOnly(2026, 6, 1), Start.AddHours(-3))]);

        Assert.Contains("- 10-year yield: 4.2 Percent, for 2026-07-12, 3 days old", background.Text);

        // In time order. Before the start: against the start. During the move: against both ends.
        Assert.Contains(
            "- 2026-07-15 10:00 UTC, 3 h before the move started: CPI came out: 322.5 Index for 2026-06\n"
            + "- 2026-07-15 13:10 UTC, 10 min after the move started, 5 min before the first alert: Fed rate decision scheduled",
            background.Text);
    }

    [Fact]
    public void Releases_after_the_first_alert_are_dropped()
    {
        // The first alert is at Start + 15 min. At it is kept; a second later is not.
        var background = Build([], NoLimit,
            releases: [new("fomc", Move.FirstEventAt)],
            released: [new("CPIAUCSL", "CPI", "Index", 322.5m, new DateOnly(2026, 6, 1), Move.FirstEventAt.AddSeconds(1))]);

        Assert.Contains("15 min after the move started, 0 min before the first alert: Fed rate decision scheduled", background.Text);
        Assert.DoesNotContain("CPI", background.Text);
        // A rule, not a budget cut: not reported.
        Assert.Empty(background.Cut);
    }

    [Fact]
    public void Windows_count_from_move_start()
    {
        // The first event is 15 minutes after the start: the windows must not use it.
        var detectedAt = Move.FirstEventAt.AddSeconds(5);

        Assert.Equal(
            new BackgroundWindows(Start.AddHours(-8), Start.AddHours(-4), detectedAt, Start),
            BackgroundBuilder.Windows(Move, detectedAt));
    }
}
