using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Data.Entities.Explanations;
using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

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

    public async Task InitializeAsync()
    {
        // Children first: both tables point at price_moves with Restrict.
        await using var db = fixture.CreateDbContext();
        await db.Explanations.ExecuteDeleteAsync(Ct);
        await db.PriceEvents.ExecuteDeleteAsync(Ct);
        await db.PriceMoves.ExecuteDeleteAsync(Ct);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static SignificanceOptions Options() => new()
    {
        ThresholdProfile = "test-v1",
        CrossSourceMagnitudeMultiplier = 2m,
        MoveJoinGap = TimeSpan.FromMinutes(30),
        MoveMaxLength = TimeSpan.FromHours(2),
    };

    private static PriceEvent Event(DeltaWindow window, DateTimeOffset endedAt, string direction = PriceEventDirection.Up) => new()
    {
        Symbol = SupportedSymbol.Gold,
        DetectedAt = endedAt,
        WindowCode = window.Code,
        WindowStartedAt = endedAt - window.Length,
        WindowEndedAt = endedAt,
        Direction = direction,
        StartMid = 4_000m,
        EndMid = direction == PriceEventDirection.Up ? 4_020m : 3_980m,
        DeltaAbsolute = direction == PriceEventDirection.Up ? 20m : -20m,
        DeltaPercent = direction == PriceEventDirection.Up ? 0.5m : -0.5m,
        VelocityPercentPerMinute = 0.01m,
        Volatility = 0.1m,
        SampleCount = 6,
        SourceCode = ApiNinjasSource.SourceCode,
        BaselineSourceCode = ApiNinjasSource.SourceCode,
        IsCrossSource = false,
        ThresholdProfile = "test-v1",
        TriggeredRule = "magnitude >= 0.25%",
    };

    // Saves the event as the poller does, then groups it on the same context.
    private static async Task<long> SaveAndAttachAsync(AurumDbContext db, PriceEvent e)
    {
        var eventId = await PriceEventSql.InsertAsync(db, e, TimeSpan.FromMinutes(1), e.DetectedAt, Ct)
            ?? throw new InvalidOperationException("The test event was held back by the waiting period.");
        await PriceMoveGrouping.AttachAsync(db, eventId, e, Options(), e.DetectedAt, Ct);
        return eventId;
    }

    // One context per call, so a second call behaves like a later poll.
    private async Task<long> SaveAndAttachAsync(PriceEvent e)
    {
        await using var db = fixture.CreateDbContext();
        return await SaveAndAttachAsync(db, e);
    }

    private async Task<(List<PriceMove> Moves, List<Explanation> Explanations, List<PriceEvent> Events)> ReadAllAsync()
    {
        await using var db = fixture.CreateDbContext();
        return (
            await db.PriceMoves.OrderBy(m => m.FirstEventAt).ToListAsync(Ct),
            await db.Explanations.ToListAsync(Ct),
            await db.PriceEvents.OrderBy(x => x.Id).ToListAsync(Ct));
    }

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
        // One context for both, as one poll will use: the second query must see the first's move.
        await using (var db = fixture.CreateDbContext())
        {
            await SaveAndAttachAsync(db, Event(DeltaWindow.FifteenMinutes, Opened));
            await SaveAndAttachAsync(db, Event(DeltaWindow.OneHour, Opened));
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

        // A new context stands in for a restarted process: nothing about the move is in memory.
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
        await using (var db = fixture.CreateDbContext(interceptor: new FailingExplanationSaveInterceptor()))
        {
            var e = Event(DeltaWindow.FifteenMinutes, Opened);
            eventId = (await PriceEventSql.InsertAsync(db, e, TimeSpan.FromMinutes(1), e.DetectedAt, Ct))!.Value;

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                PriceMoveGrouping.AttachAsync(db, eventId, e, Options(), e.DetectedAt, Ct));
        }

        var (moves, explanations, events) = await ReadAllAsync();
        Assert.Empty(moves);
        Assert.Empty(explanations);
        Assert.Null(Assert.Single(events, x => x.Id == eventId).MoveId);
    }

    /// <summary>Fails any save that adds an explanation.</summary>
    private sealed class FailingExplanationSaveInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            eventData.Context!.ChangeTracker.Entries<Explanation>().Any(x => x.State == EntityState.Added)
                ? throw new DbUpdateException("Explanation save failed on purpose.")
                : base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
