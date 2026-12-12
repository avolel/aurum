using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// AttachAsync on a real Postgres: which move an event lands in, and that each move queues one
/// explanation (D-32). The joining rule itself is covered in PriceMoveGroupingTests.
/// </summary>
[Collection(PostgresCollection.Name)]
public class PriceMoveGroupingDatabaseTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private static readonly DateTimeOffset Opened = PostgresFixture.RecentMinute;

    // Children first: both tables point at price_moves with Restrict.
    public Task InitializeAsync() => fixture.ClearAsync("explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves");

    public Task DisposeAsync() => Task.CompletedTask;

    private static SignificanceOptions Options() => new()
    {
        ThresholdProfile = "test-v1",
        CrossSourceMagnitudeMultiplier = 2m,
        MoveJoinGap = TimeSpan.FromMinutes(30),
        MoveMaxLength = TimeSpan.FromHours(2),
    };

    private static NewPriceEvent Event(DeltaWindow window, DateTimeOffset endedAt, string direction = PriceEventDirection.Up) =>
        TestEvents.Gold(window, endedAt, direction);

    private static Task<long?> InsertAsync(AsyncServiceScope scope, NewPriceEvent e) =>
        scope.ServiceProvider.GetRequiredService<IPriceEventRepository>()
            .InsertUnlessRecentAsync(e, TimeSpan.FromMinutes(1), e.DetectedAt, Ct);

    private static Task<long> AttachAsync(AsyncServiceScope scope, long eventId, NewPriceEvent e)
    {
        var services = scope.ServiceProvider;
        return PriceMoveGrouping.AttachAsync(
            services.GetRequiredService<IPriceMoveRepository>(),
            services.GetRequiredService<IExplanationRepository>(),
            services.GetRequiredService<IPriceEventRepository>(),
            services.GetRequiredService<IUnitOfWork>(),
            eventId, e, Options(), e.DetectedAt, Ct);
    }

    // Saves the event as the poller does, then groups it in the same scope.
    private static async Task<long> SaveAndAttachAsync(AsyncServiceScope scope, NewPriceEvent e)
    {
        var eventId = await InsertAsync(scope, e)
            ?? throw new InvalidOperationException("The test event was held back by the waiting period.");
        await AttachAsync(scope, eventId, e);
        return eventId;
    }

    // One scope per call, so a second call behaves like a later poll.
    private async Task<long> SaveAndAttachAsync(NewPriceEvent e)
    {
        await using var scope = fixture.CreateScope();
        return await SaveAndAttachAsync(scope, e);
    }

    private sealed record StoredExplanation(long MoveId, string Status);

    private sealed record StoredEvent(long Id, long? MoveId);

    // Every row, by SQL: the repositories read only the newest move, and no event's MoveId.
    private async Task<(List<PriceMoveDto> Moves, List<StoredExplanation> Explanations, List<StoredEvent> Events)> ReadAllAsync() => (
        await fixture.QueryAsync<PriceMoveDto>($"""
            SELECT "Id", "Symbol", "Direction", "StartedAt", "FirstEventAt", "LastEventAt"
            FROM price_moves ORDER BY "FirstEventAt"
            """),
        await fixture.QueryAsync<StoredExplanation>($"""SELECT "MoveId", "Status" FROM explanations"""),
        await fixture.QueryAsync<StoredEvent>($"""SELECT "Id", "MoveId" FROM price_events ORDER BY "Id" """));

    [Fact]
    public async Task New_move_queues_one_waiting_explanation()
    {
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened));

        var (moves, explanations, events) = await ReadAllAsync();
        var move = Assert.Single(moves);
        Assert.Equal(Opened - DeltaWindow.FifteenMinutes.Length, move.StartedAt);
        Assert.Equal(Opened, move.FirstEventAt);
        Assert.Equal(Opened, move.LastEventAt);
        var explanation = Assert.Single(explanations);
        Assert.Equal(move.Id, explanation.MoveId);
        Assert.Equal(ExplanationStatus.Waiting, explanation.Status);
        Assert.Equal(move.Id, Assert.Single(events).MoveId);
    }

    [Fact]
    public async Task Joining_event_does_not_queue_a_second_explanation()
    {
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened));
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(15)));

        var (moves, explanations, events) = await ReadAllAsync();
        var move = Assert.Single(moves);
        Assert.Equal(Opened.AddMinutes(15), move.LastEventAt);
        Assert.Single(explanations);
        Assert.All(events, x => Assert.Equal(move.Id, x.MoveId));
    }

    [Fact]
    public async Task Nested_windows_in_one_poll_share_one_move()
    {
        // One scope for both, as one poll will use: the second query must see the first's move.
        await using (var scope = fixture.CreateScope())
        {
            await SaveAndAttachAsync(scope, Event(DeltaWindow.FifteenMinutes, Opened));
            await SaveAndAttachAsync(scope, Event(DeltaWindow.OneHour, Opened));
        }

        var (moves, explanations, _) = await ReadAllAsync();
        var move = Assert.Single(moves);
        Assert.Equal(Opened - DeltaWindow.OneHour.Length, move.StartedAt); // the earliest start wins
        Assert.Single(explanations);
    }

    [Fact]
    public async Task Open_move_is_found_after_a_restart()
    {
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened));

        // A new scope stands in for a restarted process: nothing about the move is in memory.
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(15)));

        var (moves, explanations, _) = await ReadAllAsync();
        Assert.Single(moves);
        Assert.Single(explanations);
    }

    [Fact]
    public async Task Event_past_the_join_gap_starts_a_second_move()
    {
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened));
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(45)));

        var (moves, explanations, events) = await ReadAllAsync();
        Assert.Equal(2, moves.Count);
        Assert.Equal(2, explanations.Count);
        Assert.Equal(moves[0].Id, events[0].MoveId);
        Assert.Equal(moves[1].Id, events[1].MoveId);
    }

    [Fact]
    public async Task Rise_after_a_fall_joins_the_earlier_rising_move()
    {
        // The newest move of any direction is the fall; the query must look for the newest rise.
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened));
        await SaveAndAttachAsync(Event(DeltaWindow.FiveMinutes, Opened.AddMinutes(5), PriceEventDirection.Down));
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(15)));

        var (moves, explanations, events) = await ReadAllAsync();
        Assert.Equal(2, moves.Count);
        Assert.Equal(2, explanations.Count);
        Assert.Equal(events[0].MoveId, events[2].MoveId);
        Assert.NotEqual(events[0].MoveId, events[1].MoveId);
    }

    [Fact]
    public async Task Event_ending_before_the_last_event_does_not_move_it_back()
    {
        await SaveAndAttachAsync(Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(15)));
        await SaveAndAttachAsync(Event(DeltaWindow.OneHour, Opened)); // a replayed, older end time

        var move = Assert.Single((await ReadAllAsync()).Moves);
        Assert.Equal(Opened.AddMinutes(15), move.LastEventAt);
        Assert.Equal(Opened - DeltaWindow.OneHour.Length, move.StartedAt);
    }

    [Fact]
    public async Task Failed_explanation_insert_leaves_no_move()
    {
        // The move is saved before the explanation. Without one transaction it would be left with
        // no explanation, and nothing would ever queue one.
        long eventId;
        await using (var scope = fixture.CreateScope(interceptor: new FailingExplanationSaveInterceptor()))
        {
            var e = Event(DeltaWindow.FifteenMinutes, Opened);
            eventId = (await InsertAsync(scope, e))!.Value;

            await Assert.ThrowsAsync<DbUpdateException>(() => AttachAsync(scope, eventId, e));
        }

        var (moves, explanations, events) = await ReadAllAsync();
        Assert.Empty(moves);
        Assert.Empty(explanations);
        Assert.Null(Assert.Single(events, x => x.Id == eventId).MoveId);
    }
}
