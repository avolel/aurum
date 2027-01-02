using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing;
using Aurum.App.Infrastructure.Pricing.Cache;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Jobs;
using Aurum.App.Infrastructure.Pricing.Realtime;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// The poller's cadence decisions and its projection onto <c>price_sources</c>.
/// </summary>
/// <remarks>
/// Against a real Postgres because the projection is half the subject and it writes real rows.
/// The feed is a script, so nothing here touches HTTP or the quota ledger.
/// </remarks>
[Collection(PostgresCollection.Name)]
public class PricePollingServiceTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    /// <summary>
    /// How long a test waits for a poll it expects. Generous: this bounds a thread-pool hop, not
    /// the clock, which is fake. A test that needs more than this is racing.
    /// </summary>
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long a test waits to be satisfied that a poll did <em>not</em> happen. Short, because a
    /// false pass here costs only a slow suite while a false failure costs a flaky one.
    /// </summary>
    private static readonly TimeSpan QuietTimeout = TimeSpan.FromMilliseconds(250);

    private static readonly DateTimeOffset Start = PostgresFixture.RecentMinute;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);

    private const string Primary = ApiNinjasSource.SourceCode;
    private const string Secondary = GoldApiIoSource.SourceCode;

    public async Task InitializeAsync()
    {
        // Shared database; each test starts from a clean slate for the rows it asserts on. Every
        // tick, not only this class's sources: the poller warms the latest-quote cache from the
        // newest stored tick whatever its source, and a newer leftover row would make the cache
        // drop this test's quote as older. The collection runs one class at a time.
        // Foreign-key order: explanations and events point at moves.
        await fixture.ClearAsync("explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves", "price_ticks");
        // Seeded by the migration, so reset rather than deleted. The app never clears a stamp.
        await fixture.ExecuteSqlAsync($"""
            UPDATE price_sources SET "LastSuccessAt" = NULL, "LastFailureAt" = NULL, "LastFailureReason" = NULL
            WHERE "Code" IN ({Primary}, {Secondary})
            """);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private (PricePollingService Poller, FakeTimeProvider Clock, LatestQuoteCache Cache, DeltaEngine Deltas) Build(
        IPriceFeed feed, IInterceptor? interceptor = null, IPriceBroadcaster? broadcaster = null)
    {
        var clock = new FakeTimeProvider(Start);

        // Scoped, as in the app: a poll's repositories and unit of work share its scope's one context.
        var scopes = fixture.CreateScopeFactory(clock, interceptor, services => services.AddSingleton(feed));
        var sources = TestPriceSources.ForChain((Primary, 1, true), (Secondary, 2, true));
        var polling = Options.Create(new PricePollingOptions { PollInterval = PollInterval });

        // The real cache rather than a stub: the order tests below are about what it holds after
        // the poller has written to it, and a stub would assert the poller called a method.
        var cache = new LatestQuoteCache(scopes, sources, clock, polling, new ListAppLog<LatestQuoteCache>());

        var deltas = new DeltaEngine(
            scopes, Options.Create(new DeltaEngineOptions()), clock, new ListAppLog<DeltaEngine>());

        // Only 5m has a threshold, so a test controls exactly which window can fire.
        var significance = new SignificanceOptions
        {
            ThresholdProfile = "test-v1",
            CrossSourceMagnitudeMultiplier = 2m,
            MoveJoinGap = TimeSpan.FromMinutes(30),
            MoveMaxLength = TimeSpan.FromHours(2),
        };
        significance.Windows[DeltaWindow.FiveMinutes.Code] =
            new SignificanceWindowOptions { MinPercent = 0.25m, Cooldown = TimeSpan.FromMinutes(5) };

        var poller = new PricePollingService(
            scopes, sources, clock, polling, Options.Create(new PriceFeedResilienceOptions()),
            cache, deltas, Options.Create(significance),
            broadcaster ?? new RecordingBroadcaster(), new ListAppLog<PricePollingService>());

        return (poller, clock, cache, deltas);
    }

    private static PriceFeedResult Quote(string sourceCode, IReadOnlyList<SourceAttempt> attempts) =>
        new(
            PriceQuote.Normalize(SupportedSymbol.Gold, Start, Start, null, null, 4_000m, sourceCode),
            Primary,
            attempts);

    /// <summary>
    /// Waits until a poll's database side effects are visible.
    /// </summary>
    /// <remarks>
    /// <see cref="ScriptedPriceFeed.WaitForCallAsync"/> completes when the feed is <em>entered</em>,
    /// before the save, so asserting straight after it races. Polls on the real clock, which is
    /// what drives the thread-pool hop and the round trip.
    /// </remarks>
    private static async Task WaitUntilAsync(Func<Task<bool>> condition, string because)
    {
        var deadline = DateTime.UtcNow + CallTimeout;

        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(25, Ct);
        }

        Assert.Fail($"Timed out waiting for {because}.");
    }

    private async Task<PriceSourceRow> SourceAsync(string code)
    {
        await using var scope = fixture.CreateScope();
        var all = await scope.ServiceProvider.GetRequiredService<IPriceSourceRepository>().GetAllAsync(Ct);
        return all.Single(s => s.Code == code);
    }

    /// <summary>Stamps a failure the way a poll does, for a test that needs an earlier one.</summary>
    private async Task RecordFailureAsync(string code, string reason, DateTimeOffset at)
    {
        await using var scope = fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IPriceSourceRepository>()
            .RecordAttemptsAsync([new PriceSourceAttempt(code, false, reason)], at, Ct);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
    }

    private async Task<bool> HasTickAtAsync(DateTimeOffset observedAt) => (await fixture.QueryAsync<bool>(
        $"""SELECT EXISTS (SELECT 1 FROM price_ticks WHERE "ObservedAt" = {observedAt}) AS "Value" """)).Single();

    private async Task<bool> HasTickFromAsync(string sourceCode) => (await fixture.QueryAsync<bool>(
        $"""SELECT EXISTS (SELECT 1 FROM price_ticks WHERE "SourceCode" = {sourceCode}) AS "Value" """)).Single();

    private async Task<bool> HasEventAsync() => await fixture.CountRowsAsync("price_events") > 0;

    /// <summary>
    /// <see cref="WaitUntilAsync"/> for the in-memory cache: the poller records after the feed
    /// returns, so the same race applies, with no database to poll.
    /// </summary>
    private static async Task<LatestQuoteSnapshot> WaitForCachedAsync(ILatestQuoteCache cache, string symbol)
    {
        var deadline = DateTime.UtcNow + CallTimeout;

        while (DateTime.UtcNow < deadline)
        {
            if (cache.Get(symbol) is { } snapshot)
            {
                return snapshot;
            }

            await Task.Delay(25, Ct);
        }

        Assert.Fail($"Timed out waiting for a cached {symbol} quote.");
        return null!;
    }

    private static async Task AssertNoFurtherCallAsync(ScriptedPriceFeed feed, int expected)
    {
        var next = feed.WaitForCallAsync(expected + 1);
        var finished = await Task.WhenAny(next, Task.Delay(QuietTimeout, Ct));

        Assert.NotSame(next, finished);
        Assert.Equal(expected, feed.CallCount);
    }

    [Fact]
    public async Task Poller_sleeps_until_the_earliest_reset_when_every_source_is_out_of_quota()
    {
        var soon = Start.AddHours(1);

        var feed = new ScriptedPriceFeed(_ => throw new AllSourcesFailedException(
            SupportedSymbol.Gold,
            [
                new SourceAttempt(Primary, SourceAttemptOutcome.QuotaExhausted, "spent", null, Start.AddDays(30)),
                new SourceAttempt(Secondary, SourceAttemptOutcome.QuotaExhausted, "spent", null, soon),
            ]));

        var (poller, clock, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            // The immediate poll on startup. Awaiting it — rather than advancing and asserting —
            // is what makes everything after this deterministic.
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);

            // One cadence interval is not enough: the poller is asleep until the earliest reset.
            clock.Advance(PollInterval);
            await AssertNoFurtherCallAsync(feed, 1);

            // Still nothing a minute before the reset.
            clock.Advance(TimeSpan.FromMinutes(59) - PollInterval);
            await AssertNoFurtherCallAsync(feed, 1);

            // And a poll at the reset. Earliest, not the +30d one.
            clock.Advance(TimeSpan.FromMinutes(1));
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task Poller_stays_on_cadence_when_only_some_sources_are_out_of_quota()
    {
        // The regression guard against the AllQuotaExhausted clause being deleted, or against
        // AllQuotaExhausted being weakened to "any". One funded source is serving every poll.
        var feed = new ScriptedPriceFeed(_ => Quote(Secondary,
        [
            new SourceAttempt(Primary, SourceAttemptOutcome.QuotaExhausted, "spent", null, Start.AddDays(30)),
            new SourceAttempt(Secondary, SourceAttemptOutcome.Success),
        ]));

        var (poller, clock, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(3).WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task Poller_stays_on_cadence_when_a_circuit_is_open()
    {
        // An open circuit clears on the break duration, which is minutes. Sleeping to a quota
        // reset over it would idle the feed for up to a month for a reason that was never quota.
        var feed = new ScriptedPriceFeed(_ => throw new AllSourcesFailedException(
            SupportedSymbol.Gold,
            [
                new SourceAttempt(Primary, SourceAttemptOutcome.SkippedCircuitOpen),
                new SourceAttempt(Secondary, SourceAttemptOutcome.QuotaExhausted, "spent", null, Start.AddDays(30)),
            ]));

        var (poller, clock, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task Poller_stays_on_cadence_when_every_source_faults()
    {
        var feed = new ScriptedPriceFeed(_ => throw new AllSourcesFailedException(
            SupportedSymbol.Gold,
            [
                new SourceAttempt(Primary, SourceAttemptOutcome.Faulted, "HTTP 503.", new HttpRequestException()),
                new SourceAttempt(Secondary, SourceAttemptOutcome.Faulted, "HTTP 500.", new HttpRequestException()),
            ]));

        var (poller, clock, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task A_successful_poll_persists_the_tick_and_stamps_both_sources()
    {
        var feed = new ScriptedPriceFeed(_ => Quote(Secondary,
        [
            new SourceAttempt(Primary, SourceAttemptOutcome.Faulted, "HTTP 503 Service Unavailable.",
                new HttpRequestException()),
            new SourceAttempt(Secondary, SourceAttemptOutcome.Success),
        ]));

        var (poller, _, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(() => HasTickFromAsync(Secondary), "the tick to be persisted");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        await using (var scope = fixture.CreateScope())
        {
            // The table was emptied first, so the latest tick is the only one.
            var tick = await scope.ServiceProvider.GetRequiredService<IPriceTickRepository>().GetLatestAsync(SupportedSymbol.Gold, Ct);
            Assert.Equal((Secondary, 4_000m), (tick?.SourceCode, tick?.Mid));
        }

        var faulted = await SourceAsync(Primary);
        Assert.Equal(Start, faulted.LastFailureAt);
        Assert.Equal("HTTP 503 Service Unavailable.", faulted.LastFailureReason);
        Assert.Null(faulted.LastSuccessAt);

        var served = await SourceAsync(Secondary);
        Assert.Equal(Start, served.LastSuccessAt);
    }

    [Fact]
    public async Task Success_no_longer_clears_the_last_failure_reason()
    {
        await RecordFailureAsync(Secondary, "yesterday's outage", Start.AddDays(-1));

        var feed = new ScriptedPriceFeed(_ => Quote(Secondary,
            [new SourceAttempt(Secondary, SourceAttemptOutcome.Success)]));

        var (poller, _, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(async () => (await SourceAsync(Secondary)).LastSuccessAt != null,
                "the success stamp to be written");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        var served = await SourceAsync(Secondary);

        // It used to null the reason while leaving LastFailureAt set, producing rows that assert a
        // failure at a timestamp with no reason for it. Both persist now; a reader tells current
        // from historical by comparing the two timestamps.
        Assert.Equal("yesterday's outage", served.LastFailureReason);
        Assert.Equal(Start.AddDays(-1), served.LastFailureAt);
        Assert.Equal(Start, served.LastSuccessAt);
    }

    [Fact]
    public async Task A_circuit_skip_does_not_overwrite_the_fault_that_opened_it()
    {
        await RecordFailureAsync(Primary, "HTTP 503 Service Unavailable.", Start.AddMinutes(-10));

        var feed = new ScriptedPriceFeed(_ => Quote(Secondary,
        [
            new SourceAttempt(Primary, SourceAttemptOutcome.SkippedCircuitOpen),
            new SourceAttempt(Secondary, SourceAttemptOutcome.Success),
        ]));

        var (poller, _, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(async () => (await SourceAsync(Secondary)).LastSuccessAt != null,
                "the poll to finish");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        var skipped = await SourceAsync(Primary);

        // The source produced no new evidence, so stamping "circuit open" here would erase the one
        // thing an operator needs: why it opened.
        Assert.Equal("HTTP 503 Service Unavailable.", skipped.LastFailureReason);
        Assert.Equal(Start.AddMinutes(-10), skipped.LastFailureAt);
    }

    [Fact]
    public async Task A_total_outage_is_projected_before_the_exception_propagates()
    {
        var feed = new ScriptedPriceFeed(_ => throw new AllSourcesFailedException(
            SupportedSymbol.Gold,
            [
                new SourceAttempt(Primary, SourceAttemptOutcome.Faulted, "connection refused",
                    new HttpRequestException()),
                new SourceAttempt(Secondary, SourceAttemptOutcome.Faulted, "connection refused",
                    new HttpRequestException()),
            ]));

        var (poller, _, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(async () => (await SourceAsync(Primary)).LastFailureAt != null,
                "the outage to be projected");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        // Circuit state is authoritative but in-memory. price_sources is the only place an
        // operator can see why the feed is dark, and a total outage is when they go looking.
        var sources = new[] { await SourceAsync(Primary), await SourceAsync(Secondary) };

        Assert.All(sources, source =>
        {
            Assert.Equal("connection refused", source.LastFailureReason);
            Assert.Equal(Start, source.LastFailureAt);
        });

        Assert.False(await HasTickFromAsync(Primary));
        Assert.False(await HasTickFromAsync(Secondary));
    }

    /// <summary>
    /// The order rule — memory, then database — as a test. The tick's source is not seeded in
    /// <c>price_sources</c>, so its foreign key fails <c>SaveChangesAsync</c> on every poll.
    /// </summary>
    /// <remarks>
    /// If <c>Record</c> moved below the save, the throw would skip it and the wait would time out.
    /// Mutation-checked by making exactly that move.
    /// </remarks>
    [Fact]
    public async Task A_poll_writes_the_cache_before_it_persists()
    {
        const string Unseeded = "not-in-price-sources";

        var feed = new ScriptedPriceFeed(_ => Quote(Unseeded,
            [new SourceAttempt(Unseeded, SourceAttemptOutcome.Success)]));

        var (poller, _, cache, _) = Build(feed);
        await poller.StartAsync(Ct);

        LatestQuoteSnapshot cached;
        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            cached = await WaitForCachedAsync(cache, SupportedSymbol.Gold);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        Assert.Equal(Unseeded, cached.Value.Quote.SourceCode);

        // And the database never got it, so the cached price is one the save would have lost.
        Assert.False(await HasTickFromAsync(Unseeded));
    }

    [Fact]
    public async Task A_failed_poll_leaves_the_previous_quote_in_place()
    {
        var feed = new ScriptedPriceFeed(call => call == 0
            ? Quote(Primary, [new SourceAttempt(Primary, SourceAttemptOutcome.Success)])
            : throw new AllSourcesFailedException(
                SupportedSymbol.Gold,
                [
                    new SourceAttempt(Primary, SourceAttemptOutcome.Faulted, "HTTP 503.", new HttpRequestException()),
                    new SourceAttempt(Secondary, SourceAttemptOutcome.Faulted, "HTTP 500.", new HttpRequestException()),
                ]));

        var (poller, clock, cache, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitForCachedAsync(cache, SupportedSymbol.Gold);

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);

            // The failed poll's projection is its last side effect, so once it is visible the
            // poll has finished and anything it was going to do to the cache, it has done.
            await WaitUntilAsync(async () => (await SourceAsync(Primary)).LastFailureAt != null,
                "the failed poll to finish");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        var held = cache.Get(SupportedSymbol.Gold)!;

        // The first poll's quote, untouched, and older by exactly the interval that went by. A
        // failed poll writes nothing to the cache; price_sources is where its reason lives.
        Assert.Equal(Start, held.Value.Quote.ObservedAt);
        Assert.Equal([Primary], held.Value.AttemptedSources);
        Assert.Equal(PollInterval, held.Age);
    }

    [Fact]
    public async Task A_poll_records_into_the_delta_engine()
    {
        var feed = new ScriptedPriceFeed(_ => Quote(Primary,
            [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]));

        var (poller, _, cache, deltas) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);

            // Recorded on the line after the cache, so once the cache holds the quote the engine
            // has been offered it too.
            await WaitForCachedAsync(cache, SupportedSymbol.Gold);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        var snapshot = deltas.GetSnapshot(SupportedSymbol.Gold);

        // The database holds no ticks (InitializeAsync), so warm-up created no history: a snapshot
        // here exists only because the poll recorded. One price, so every window says no answer.
        Assert.NotNull(snapshot);
        Assert.Equal(0, snapshot.DroppedOutOfOrder);
        Assert.All(snapshot.Windows.Values, Assert.Null);
    }

    [Fact]
    public async Task A_poll_whose_window_crosses_its_threshold_writes_one_event()
    {
        // 4,000 then 4,020 five minutes later: +0.5%, over the 0.25% 5m threshold.
        var feed = new ScriptedPriceFeed(call =>
        {
            var observedAt = Start + PollInterval * call;
            return new PriceFeedResult(
                PriceQuote.Normalize(SupportedSymbol.Gold, observedAt, observedAt, null, null,
                    4_000m + 20m * call, Primary),
                Primary,
                [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]);
        });

        var (poller, clock, _, _) = Build(feed);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(() => HasTickAtAsync(Start), "the first tick to be persisted");

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(HasEventAsync, "the event to be saved");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        var saved = Assert.Single(await fixture.QueryAsync<StoredEvent>($"""
            SELECT "WindowCode", "Direction", "WindowStartedAt", "WindowEndedAt", "SourceCode", "MoveId" FROM price_events
            """));

        Assert.Equal(DeltaWindow.FiveMinutes.Code, saved.WindowCode);
        Assert.Equal(PriceEventDirection.Up, saved.Direction);
        Assert.Equal(Start, saved.WindowStartedAt);
        Assert.Equal(Start + PollInterval, saved.WindowEndedAt);
        Assert.Equal(Primary, saved.SourceCode);

        // Grouped into a move, which is queued once (D-32).
        var moveId = Assert.Single(await fixture.QueryAsync<long>($"""SELECT "Id" AS "Value" FROM price_moves"""));
        Assert.Equal(moveId, saved.MoveId);
        var explanation = Assert.Single(await fixture.QueryAsync<StoredExplanation>($"""SELECT "MoveId", "Status" FROM explanations"""));
        Assert.Equal((moveId, ExplanationStatus.Waiting), (explanation.MoveId, explanation.Status));
    }

    private sealed record StoredEvent(
        string WindowCode, string Direction, DateTimeOffset WindowStartedAt, DateTimeOffset WindowEndedAt, string SourceCode, long? MoveId);

    private sealed record StoredExplanation(long MoveId, string Status);

    /// <summary>
    /// A grouping failure rolls back the whole poll's events: an event without a move would never
    /// be explained (D-32).
    /// </summary>
    /// <remarks>
    /// Without the poller's transaction, InsertAsync commits the event on its own and only the
    /// grouping rolls back, so the event survives with no move.
    /// </remarks>
    [Fact]
    public async Task A_failed_grouping_saves_no_event()
    {
        // 4,000 then 4,020 five minutes later: +0.5%, over the 0.25% 5m threshold.
        var feed = new ScriptedPriceFeed(call =>
        {
            var observedAt = Start + PollInterval * call;
            return new PriceFeedResult(
                PriceQuote.Normalize(SupportedSymbol.Gold, observedAt, observedAt, null, null,
                    4_000m + 20m * call, Primary),
                Primary,
                [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]);
        });

        var failingSave = new FailingExplanationSaveInterceptor();

        var (poller, clock, _, _) = Build(feed, failingSave);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(() => HasTickAtAsync(Start), "the first tick to be persisted");

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);

            // "No rows" holds from the start, so polling for it proves nothing. Wait for the failed
            // save instead: without the transaction, the event is committed before it.
            await failingSave.Tripped.WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        // The tick was saved before the events, so it stays (D-18).
        Assert.True(await HasTickAtAsync(Start + PollInterval));
        Assert.Equal(0, await fixture.CountRowsAsync("price_events"));
        Assert.Equal(0, await fixture.CountRowsAsync("price_moves"));
        Assert.Equal(0, await fixture.CountRowsAsync("explanations"));
    }

    /// <summary>
    /// A poll whose own tick fails to save writes no event (D-18).
    /// </summary>
    /// <remarks>
    /// Mutation-checked by moving SaveEventsAsync above SaveChangesAsync.
    /// </remarks>
    [Fact]
    public async Task A_poll_whose_tick_fails_to_save_writes_no_event()
    {
        // 4,000 then 4,020 five minutes later: +0.5%, over the 0.25% 5m threshold
        var feed = new ScriptedPriceFeed(call =>
        {
            var observedAt = Start + PollInterval * call;
            return new PriceFeedResult(
                PriceQuote.Normalize(SupportedSymbol.Gold, observedAt, observedAt, null, null,
                    4_000m + 20m * call, Primary),
                Primary,
                [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]);
        });

        // Only the second poll's tick fails: that is the poll whose window crosses the threshold
        var failingSave = new FailingTickSaveInterceptor(failAt: Start + PollInterval);

        var (poller, clock, _, _) = Build(feed, failingSave);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(() => HasTickAtAsync(Start), "the first tick to be persisted");

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);

            // "No rows" holds from the start, so polling for it proves nothing. Wait for the failed
            // save instead. In the wrong order the event is already written by then; in the right
            // order the throw skips it.
            await failingSave.Tripped.WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        Assert.False(await HasTickAtAsync(Start + PollInterval));
        Assert.False(await HasEventAsync());
    }

    /// <summary>
    /// A price whose save failed stays in the buffer, so a later event can start on it (D-16, D-18).
    /// </summary>
    [Fact]
    public async Task An_event_can_start_on_a_price_whose_save_failed()
    {
        // 4,000 then 4,020 five minutes later: +0.5%, over the 0.25% 5m threshold
        var feed = new ScriptedPriceFeed(call =>
        {
            var observedAt = Start + PollInterval * call;
            return new PriceFeedResult(
                PriceQuote.Normalize(SupportedSymbol.Gold, observedAt, observedAt, null, null,
                    4_000m + 20m * call, Primary),
                Primary,
                [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]);
        });

        // Only the first poll's tick fails: that is the price the second poll's window starts on
        var failingSave = new FailingTickSaveInterceptor(failAt: Start);

        var (poller, clock, _, _) = Build(feed, failingSave);
        await poller.StartAsync(Ct);

        try
        {
            await failingSave.Tripped.WaitAsync(CallTimeout, Ct);

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(HasEventAsync, "the event to be saved");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        var startedAt = Assert.Single(await fixture.QueryAsync<DateTimeOffset>(
            $"""SELECT "WindowStartedAt" AS "Value" FROM price_events"""));

        Assert.Equal(Start, startedAt);
        Assert.False(await HasTickAtAsync(Start));
        Assert.True(await HasTickAtAsync(Start + PollInterval));
    }

    /// <summary>
    /// An app is never told a price the database does not hold (D-19). The recorder looks for the
    /// tick at the moment it is called.
    /// </summary>
    [Fact]
    public async Task A_poll_publishes_after_the_tick_is_saved()
    {
        var tickSavedAtPublish = false;
        var broadcaster = new RecordingBroadcaster(async _ =>
        {
            tickSavedAtPublish = await HasTickAtAsync(Start);
        });

        var feed = new ScriptedPriceFeed(_ => Quote(Primary,
            [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]));

        var (poller, _, _, _) = Build(feed, broadcaster: broadcaster);
        await poller.StartAsync(Ct);

        try
        {
            await broadcaster.FirstPublish.WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        Assert.Equal([SupportedSymbol.Gold], broadcaster.Published);
        Assert.True(tickSavedAtPublish);
    }

    /// <summary>
    /// A failed send is logged and the poll carries on to its events (D-19).
    /// </summary>
    [Fact]
    public async Task A_failed_publish_still_saves_events()
    {
        // 4,000 then 4,020 five minutes later: +0.5%, over the 0.25% 5m threshold.
        var feed = new ScriptedPriceFeed(call =>
        {
            var observedAt = Start + PollInterval * call;
            return new PriceFeedResult(
                PriceQuote.Normalize(SupportedSymbol.Gold, observedAt, observedAt, null, null,
                    4_000m + 20m * call, Primary),
                Primary,
                [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]);
        });

        var broadcaster = new RecordingBroadcaster(_ => throw new InvalidOperationException("hub down"));

        var (poller, clock, _, _) = Build(feed, broadcaster: broadcaster);
        await poller.StartAsync(Ct);

        try
        {
            await feed.WaitForCallAsync(1).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(() => HasTickAtAsync(Start), "the first tick to be persisted");

            clock.Advance(PollInterval);
            await feed.WaitForCallAsync(2).WaitAsync(CallTimeout, Ct);
            await WaitUntilAsync(HasEventAsync, "the event to be saved");
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        Assert.Equal(2, broadcaster.Published.Count);
    }

    [Fact]
    public async Task A_failed_save_does_not_publish()
    {
        var feed = new ScriptedPriceFeed(_ => Quote(Primary,
            [new SourceAttempt(Primary, SourceAttemptOutcome.Success)]));

        var failingSave = new FailingTickSaveInterceptor(failAt: Start);
        var broadcaster = new RecordingBroadcaster();

        var (poller, _, _, _) = Build(feed, failingSave, broadcaster);
        await poller.StartAsync(Ct);

        try
        {
            // In the wrong order the publish has already happened by the time the save is reached.
            await failingSave.Tripped.WaitAsync(CallTimeout, Ct);
        }
        finally
        {
            await poller.StopAsync(Ct);
        }

        Assert.Empty(broadcaster.Published);
    }
}
