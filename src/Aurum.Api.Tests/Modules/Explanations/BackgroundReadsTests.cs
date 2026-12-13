using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.Macro;
using Aurum.App.DTOs.News;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Macro;
using Aurum.App.Infrastructure.Data.Repositories.News;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.Api.Tests.Modules.Explanations;

/// <summary>
/// The reads that gather a move's background (item 6, step 2). Each time range includes both ends,
/// and a row one second outside is left out.
/// </summary>
[Collection(PostgresCollection.Name)]
public class BackgroundReadsTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private static readonly DateTimeOffset From = new(2026, 7, 15, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = From.AddHours(8);
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    // The four times every range test stores: only the middle two are inside.
    private static readonly DateTimeOffset[] Edges = [From - Second, From, To, To + Second];

    // Children first. macro_observations goes with macro_series (Cascade).
    public Task InitializeAsync() => fixture.ClearAsync(
        "explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves",
        "news_articles", "macro_series", "macro_releases");

    public Task DisposeAsync() => Task.CompletedTask;

    private static T Get<T>(AsyncServiceScope scope) where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

    private static Task SaveAsync(AsyncServiceScope scope) => Get<IUnitOfWork>(scope).SaveChangesAsync(Ct);

    private static Task<long> AddMoveAsync(AsyncServiceScope scope, DateTimeOffset startedAt) =>
        Get<IPriceMoveRepository>(scope).AddAsync(
            new NewPriceMove(SupportedSymbol.Gold, PriceEventDirection.Up, startedAt, startedAt, startedAt), Ct);

    [Fact]
    public async Task Move_is_read_by_id()
    {
        await using var scope = fixture.CreateScope();
        var id = await AddMoveAsync(scope, From);

        Assert.Equal(new PriceMoveDto(id, SupportedSymbol.Gold, PriceEventDirection.Up, From, From, From),
            await Get<IPriceMoveRepository>(scope).GetAsync(id, Ct));
        Assert.Null(await Get<IPriceMoveRepository>(scope).GetAsync(id + 1, Ct));
    }

    [Fact]
    public async Task Events_are_read_by_move_oldest_first()
    {
        await using var scope = fixture.CreateScope();
        var events = Get<IPriceEventRepository>(scope);
        var move = await AddMoveAsync(scope, From);
        var otherMove = await AddMoveAsync(scope, From);

        // Stored newest first, so the order read back comes from the query. The last two are left out:
        // one belongs to another move, one to none.
        foreach (var (e, moveId) in new[]
                 {
                     (TestEvents.Gold(DeltaWindow.OneHour, To), move),
                     (TestEvents.Gold(DeltaWindow.FiveMinutes, From), move),
                     (TestEvents.Gold(DeltaWindow.OneDay, From), otherMove),
                     (TestEvents.Gold(DeltaWindow.FourHours, From), 0L),
                 })
        {
            var eventId = await events.InsertUnlessRecentAsync(e, TimeSpan.Zero, e.DetectedAt, Ct)
                ?? throw new InvalidOperationException("The test event was not stored.");
            if (moveId != 0)
            {
                await events.SetMoveIdAsync(eventId, moveId, e.DetectedAt, Ct);
            }
        }

        // Compared by window and time: the database rounds the 1h velocity to 6 places.
        Assert.Equal([("5m", From), ("1h", To)],
            (await events.GetByMoveAsync(move, Ct)).Select(e => (e.WindowCode, e.DetectedAt)));
    }

    [Fact]
    public async Task News_range_includes_both_ends()
    {
        await using var scope = fixture.CreateScope();
        Get<INewsArticleRepository>(scope).AddRange(Edges.Select((at, i) =>
            new NewNewsArticle("test", $"Story {i}", $"https://example.test/{i}", null, at)));
        await SaveAsync(scope);

        var articles = await Get<INewsArticleRepository>(scope).GetPublishedBetweenAsync(From, To, Ct);

        // Newest first.
        Assert.Equal([(To, "Story 2"), (From, "Story 1")], articles.Select(a => (a.PublishedAt, a.Title)));
    }

    [Fact]
    public async Task Releases_range_includes_both_ends()
    {
        await using var scope = fixture.CreateScope();
        var macro = Get<IMacroRepository>(scope);
        await macro.AddMissingReleaseTimesAsync("cpi", Edges, Ct);
        await macro.AddMissingReleaseTimesAsync("fomc", [To], Ct);
        await SaveAsync(scope);

        Assert.Equal(
            [new MacroReleaseRow("cpi", From), new MacroReleaseRow("cpi", To), new MacroReleaseRow("fomc", To)],
            await macro.GetReleasesBetweenAsync(From, To, Ct));
    }

    [Fact]
    public async Task Released_figures_range_includes_both_ends()
    {
        await using var scope = fixture.CreateScope();
        var macro = Get<IMacroRepository>(scope);
        var cpi = new NewMacroSeries("fred", "CPIAUCSL", "CPI", "Index", "Monthly");

        // One figure per edge, a month apart. Then a missing value inside the range, and a market
        // series, which has no release time.
        var cpiFigures = Edges.Select((at, i) => new MacroObservationValue(new DateOnly(2026, 1 + i, 1), 300m + i, at))
            .Append(new MacroObservationValue(new DateOnly(2026, 5, 1), null, From.AddHours(1)))
            .ToList();
        await macro.UpsertObservationsAsync(cpi, cpiFigures, Ct);
        await macro.UpsertObservationsAsync(new NewMacroSeries("fred", "DGS10", "10-year yield", "Percent", "Daily"),
            [new MacroObservationValue(new DateOnly(2026, 7, 15), 4.2m, null)], Ct);
        await SaveAsync(scope);

        Assert.Equal(
            [
                new MacroFigureRow("CPIAUCSL", "CPI", "Index", 301m, new DateOnly(2026, 2, 1), From),
                new MacroFigureRow("CPIAUCSL", "CPI", "Index", 302m, new DateOnly(2026, 3, 1), To),
            ],
            await macro.GetReleasedBetweenAsync(From, To, Ct));
    }
}
