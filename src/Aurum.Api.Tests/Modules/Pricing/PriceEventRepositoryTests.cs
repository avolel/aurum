using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// <c>InsertUnlessRecentAsync</c>: the waiting period and the unique rule on <c>price_events</c>, both
/// enforced by the insert (D-18).
/// </summary>
/// <remarks>
/// Each insert uses a fresh <c>DbContext</c>, as a restarted process would. Nothing is held in memory
/// between them, which is the point.
/// </remarks>
[Collection(PostgresCollection.Name)]
public class PriceEventRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private static readonly DateTimeOffset EventTime = PostgresFixture.RecentMinute;
    private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);

    // Children first: price_events points at price_moves.
    public Task InitializeAsync() => fixture.ClearAsync("explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves");

    public Task DisposeAsync() => Task.CompletedTask;

    private static NewPriceEvent Event(DateTimeOffset windowEndedAt, decimal? volatility = 0.1m) =>
        TestEvents.Gold(DeltaWindow.OneDay, windowEndedAt, percent: 1.2m, volatility: volatility);

    private async Task<long?> InsertAsync(NewPriceEvent priceEvent, TimeSpan cooldown)
    {
        await using var db = fixture.CreateDbContext();
        return await new PriceEventRepository(db).InsertUnlessRecentAsync(priceEvent, cooldown, priceEvent.DetectedAt, Ct);
    }

    private async Task<int> CountAsync()
    {
        await using var db = fixture.CreateDbContext();
        return await db.PriceEvents.CountAsync(Ct);
    }

    [Fact]
    public async Task Restart_does_not_re_emit_the_same_event()
    {
        Assert.NotNull(await InsertAsync(Event(EventTime), OneDay));
        Assert.Null(await InsertAsync(Event(EventTime), OneDay));

        Assert.Equal(1, await CountAsync());
    }

    /// <summary>
    /// The case the in-memory waiting period missed: after a restart the next poll measures the same
    /// daily move with a newer end price, so the unique rule alone does not match.
    /// </summary>
    [Fact]
    public async Task Restart_does_not_re_emit_within_the_cooldown()
    {
        Assert.NotNull(await InsertAsync(Event(EventTime), OneDay));
        Assert.Null(await InsertAsync(Event(EventTime.AddMinutes(45)), OneDay));

        Assert.Equal(1, await CountAsync());
    }

    /// <summary>
    /// Exactly one waiting period later counts as after it: the check is strictly "ended later than
    /// end minus cooldown".
    /// </summary>
    [Fact]
    public async Task Event_after_the_cooldown_is_saved()
    {
        Assert.NotNull(await InsertAsync(Event(EventTime), TimeSpan.FromHours(1)));
        Assert.NotNull(await InsertAsync(Event(EventTime.AddHours(1)), TimeSpan.FromHours(1)));

        Assert.Equal(2, await CountAsync());
    }

    [Fact]
    public async Task Event_without_volatility_is_saved_with_null()
    {
        var id = await InsertAsync(Event(EventTime, volatility: null), OneDay);

        await using var db = fixture.CreateDbContext();
        var saved = await db.PriceEvents.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(saved.Id, id); // the returned Id is the saved row's
        Assert.Null(saved.Volatility);
        Assert.Equal(EventTime, saved.CreatedAt);
    }

    [Fact]
    public async Task SetMoveIdAsync_points_the_event_at_its_move()
    {
        var eventId = (await InsertAsync(Event(EventTime), OneDay))!.Value;
        await using var db = fixture.CreateDbContext();
        var moveId = await new PriceMoveRepository(db).AddAsync(
            new NewPriceMove(SupportedSymbol.Gold, PriceEventDirection.Up, EventTime - OneDay, EventTime, EventTime), Ct);

        await new PriceEventRepository(db).SetMoveIdAsync(eventId, moveId, EventTime.AddMinutes(1), Ct);

        var saved = await db.PriceEvents.AsNoTracking().SingleAsync(Ct);
        Assert.Equal((moveId, EventTime.AddMinutes(1)), (saved.MoveId, saved.UpdatedAt));
    }
}
