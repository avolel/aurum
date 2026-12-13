using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Explanations.Handlers.Queries;
using Aurum.App.Application.Explanations.Queries;
using Aurum.App.DTOs.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Handlers;

/// <remarks>Real Postgres: the subject is the join, the keyset filter and the subqueries they become.</remarks>
[Collection(PostgresCollection.Name)]
public class GetExplanationsQueryHandlerTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 3, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(T0);

    private ExplanationSeeder? _seeder;

    private ExplanationSeeder Seed => _seeder ??= new(fixture, _clock);

    // Children first: each table points at the next with Restrict.
    public Task InitializeAsync() => fixture.ClearAsync(
        "explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves", "news_articles");

    public Task DisposeAsync() => Task.CompletedTask;

    private static readonly NewExplanationFactor[] OneFactor = [new("DollarStrength", 70, IsMain: true)];

    private async Task<CursorPage<ExplanationListItemDto>> HandleAsync(
        int? limit = null, string? cursor = null, string symbol = SupportedSymbol.Gold, string? status = null)
    {
        await using var scope = fixture.CreateScope();

        return await new GetExplanationsQueryHandler(scope.ServiceProvider.GetRequiredService<IExplanationRepository>())
            .Handle(new GetExplanationsQuery(symbol, status, limit, cursor), CancellationToken.None);
    }

    private async Task<List<long>> WalkAllPagesAsync(int limit)
    {
        var ids = new List<long>();
        string? cursor = null;

        for (var pages = 0; pages < 20; pages++)
        {
            var page = await HandleAsync(limit, cursor);
            ids.AddRange(page.Items.Select(x => x.Id));

            if ((cursor = page.NextCursor) is null)
            {
                return ids;
            }
        }

        Assert.Fail("Still returning a NextCursor after 20 pages.");
        return ids;
    }

    [Fact]
    public async Task Handle_WalkingEveryPage_ReturnsEachRowOnceNewestFirst()
    {
        var queued = new List<long>();
        for (var i = 0; i < 5; i++)
        {
            queued.Add((await Seed.QueueAsync()).Single().Id);
            _clock.Advance(TimeSpan.FromMinutes(10));
        }

        Assert.Equal(Enumerable.Reverse(queued), await WalkAllPagesAsync(limit: 2));
    }

    [Fact]
    public async Task Handle_RowsQueuedInOneSaveSplitAcrossAPage_NeitherRepeatNorSkip()
    {
        var first = (await Seed.QueueAsync()).Single().Id;
        _clock.Advance(TimeSpan.FromMinutes(10));
        // Three rows with the same CreatedAt: Id alone orders them.
        var together = (await Seed.QueueAsync(count: 3)).Select(q => q.Id).ToList();

        Assert.Equal([.. Enumerable.Reverse(together), first], await WalkAllPagesAsync(limit: 2));
    }

    [Fact]
    public async Task Handle_ExactlyLimitRowsLeft_HasNoNextCursor()
    {
        await Seed.QueueAsync(count: 2);

        var page = await HandleAsync(limit: 2);

        Assert.Equal(2, page.Items.Count);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task Handle_FiltersByStatus()
    {
        var ids = (await Seed.QueueAsync(count: 3)).Select(q => q.Id).ToList();
        await Seed.PublishAsync(ids[0], OneFactor, []);
        await Seed.MarkFailedAsync(ids[1], "gave up");

        Assert.Equal([ids[0]], (await HandleAsync(status: ExplanationStatus.Published)).Items.Select(x => x.Id));
        Assert.Equal([ids[1]], (await HandleAsync(status: ExplanationStatus.Failed)).Items.Select(x => x.Id));
        Assert.Equal([ids[2]], (await HandleAsync(status: ExplanationStatus.Waiting)).Items.Select(x => x.Id));
        Assert.Empty((await HandleAsync(status: ExplanationStatus.AwaitingConfirmation)).Items);
        Assert.Equal(3, (await HandleAsync()).Items.Count);
    }

    [Fact]
    public async Task Handle_FiltersBySymbolIgnoringCase()
    {
        var gold = (await Seed.QueueAsync()).Single().Id;
        await Seed.QueueAsync(symbol: SupportedSymbol.Silver);

        var page = await HandleAsync(symbol: "xauusd");

        Assert.Equal([gold], page.Items.Select(x => x.Id));
    }

    [Fact]
    public async Task Handle_EmptyTable_ReturnsNoItemsAndNoCursor()
    {
        var page = await HandleAsync();

        Assert.Empty(page.Items);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task Handle_WaitingRow_ComesBackWithItsNullFields()
    {
        var (id, _) = (await Seed.QueueAsync()).Single();

        var item = Assert.Single((await HandleAsync()).Items);

        Assert.Equal(
            new ExplanationListItemDto(
                id, SupportedSymbol.Gold, PriceEventDirection.Up, T0.AddHours(-1), T0,
                LargestDeltaPercent: null, ExplanationStatus.Waiting, Reason: null, MainCause: null, Confidence: null,
                CheckScore: null, Summary: null, QueuedAt: T0, FinishedAt: null),
            item);
    }

    [Fact]
    public async Task Handle_PublishedRow_HasItsMainCauseAndResult()
    {
        var (id, _) = (await Seed.QueueAsync()).Single();
        await Seed.PublishAsync(id, [new("GeopoliticalRisk", 80, IsMain: false), new("DollarStrength", 60, IsMain: true)], []);

        var item = Assert.Single((await HandleAsync()).Items);

        Assert.Equal((ExplanationStatus.Published, "DollarStrength", 60, 85, "Gold rose. The dollar fell.", T0),
            (item.Status, item.MainCause, item.Confidence, item.CheckScore, item.Summary, item.FinishedAt));
    }

    [Fact]
    public async Task Handle_FallingMove_LargestDeltaIsTheMostNegativeEvent()
    {
        var (_, moveId) = (await Seed.QueueAsync(direction: PriceEventDirection.Down)).Single();
        await Seed.AddEventAsync(moveId, -0.30m);
        await Seed.AddEventAsync(moveId, -0.45m);
        await Seed.AddEventAsync(moveId, -0.26m);

        var item = Assert.Single((await HandleAsync()).Items);

        Assert.Equal((PriceEventDirection.Down, -0.45m), (item.Direction, item.LargestDeltaPercent));
    }

    [Fact]
    public async Task Handle_RisingMove_LargestDeltaIsTheBiggestEvent()
    {
        var (_, moveId) = (await Seed.QueueAsync()).Single();
        await Seed.AddEventAsync(moveId, 0.30m);
        await Seed.AddEventAsync(moveId, 0.52m);

        Assert.Equal(0.52m, Assert.Single((await HandleAsync()).Items).LargestDeltaPercent);
    }
}
