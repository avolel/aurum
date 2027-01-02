using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Data.Repositories.Quota;
using Aurum.App.Infrastructure.Pricing;
using Aurum.App.Infrastructure.Pricing.Quota;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// The contract <see cref="PostgresQuotaGovernor"/> has to satisfy.
/// </summary>
/// <remarks>
/// The first test is the one that matters: a counter that resets with the process can quietly
/// spend a month's budget in an afternoon.
/// </remarks>
[Collection(PostgresCollection.Name)]
public class QuotaGovernorTests(PostgresFixture fixture) : IAsyncLifetime
{
    private const string SourceCode = "test-source";
    private static CancellationToken Ct => CancellationToken.None;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.Zero));
    private IOptions<PriceSourcesOptions> _sources = TestPriceSources.For(SourceCode);

    // Each test starts from an empty ledger; the fixture's database is shared.
    public Task InitializeAsync() => fixture.ClearAsync("api_quota_windows");

    public Task DisposeAsync() => Task.CompletedTask;

    // A scope stands in for one request or one process: its own context and repository.
    private IQuotaGovernor NewGovernor(AsyncServiceScope scope, ListAppLog<PostgresQuotaGovernor>? logger = null) =>
        new PostgresQuotaGovernor(
            scope.ServiceProvider.GetRequiredService<IQuotaWindowRepository>(), _clock,
            logger ?? new ListAppLog<PostgresQuotaGovernor>(), _sources);

    // The first acquire creates the period's row with this limit, so no row needs seeding.
    private void Limit(int requestLimit) => _sources = TestPriceSources.For(SourceCode, requestLimit);

    /// <summary>
    /// Budget survives a process restart. A second governor over a fresh scope stands in for
    /// the restarted process.
    /// </summary>
    [Fact]
    public async Task Budget_survives_a_restart()
    {
        const int limit = 5;
        Limit(limit);

        await using (var scope = fixture.CreateScope(_clock))
        {
            var governor = NewGovernor(scope);
            for (var i = 0; i < 3; i++)
            {
                Assert.True((await governor.AcquireAsync(SourceCode, Ct)).Granted);
            }
        }

        // Restart: new scope, new governor, same database.
        await using (var scope = fixture.CreateScope(_clock))
        {
            var governor = NewGovernor(scope);
            var status = await governor.GetStatusAsync(SourceCode, Ct);

            Assert.Equal(3, status.Used);
            Assert.Equal(limit, status.Limit);
        }
    }

    [Fact]
    public async Task Acquire_is_denied_once_the_budget_is_spent()
    {
        Limit(2);
        await using var scope = fixture.CreateScope(_clock);
        var governor = NewGovernor(scope);

        Assert.True((await governor.AcquireAsync(SourceCode, Ct)).Granted);
        Assert.True((await governor.AcquireAsync(SourceCode, Ct)).Granted);

        var denied = await governor.AcquireAsync(SourceCode, Ct);
        Assert.False(denied.Granted);
        Assert.Equal(0, denied.Remaining);
        Assert.True(denied.ResetsAt > _clock.GetUtcNow());
    }

    /// <summary>
    /// N racing callers against a budget of M must grant exactly min(N, M). Each gets its own
    /// DbContext: the concurrency under test is between database transactions.
    /// </summary>
    [Fact]
    public async Task Concurrent_acquires_never_oversubscribe()
    {
        const int limit = 10;
        const int callers = 40;
        Limit(limit);

        var results = await Task.WhenAll(Enumerable.Range(0, callers).Select(async _ =>
        {
            await using var scope = fixture.CreateScope(_clock);
            return await NewGovernor(scope).AcquireAsync(SourceCode, Ct);
        }));

        Assert.Equal(limit, results.Count(r => r.Granted));
    }

    /// <summary>First acquire in a period must create its own counter row.</summary>
    [Fact]
    public async Task First_acquire_in_a_period_creates_the_window()
    {
        await using var scope = fixture.CreateScope(_clock);
        var governor = NewGovernor(scope);

        var lease = await governor.AcquireAsync(SourceCode, Ct);

        Assert.True(lease.Granted);
        Assert.Equal(1, (await governor.GetStatusAsync(SourceCode, Ct)).Used);
    }

    /// <summary>
    /// Crossing a period boundary restores budget without any scheduled job — the period key
    /// changing is the whole mechanism.
    /// </summary>
    [Fact]
    public async Task Budget_returns_when_the_period_rolls()
    {
        Limit(1);
        await using var scope = fixture.CreateScope(_clock);
        var governor = NewGovernor(scope);

        Assert.True((await governor.AcquireAsync(SourceCode, Ct)).Granted);
        Assert.False((await governor.AcquireAsync(SourceCode, Ct)).Granted);

        _clock.Advance(TimeSpan.FromDays(20)); // 2026-07-15 -> 2026-08-04

        Assert.True((await governor.AcquireAsync(SourceCode, Ct)).Granted);
    }

    /// <summary>
    /// The provider is authoritative, so a 429 zeroes the rest of the period rather than bumping
    /// the counter by one.
    /// </summary>
    [Fact]
    public async Task Provider_rejection_clamps_the_remaining_budget()
    {
        Limit(100);
        await using var scope = fixture.CreateScope(_clock);
        var governor = NewGovernor(scope);

        Assert.True((await governor.AcquireAsync(SourceCode, Ct)).Granted);
        await governor.ReportProviderRejectionAsync(SourceCode, Ct);

        Assert.False((await governor.AcquireAsync(SourceCode, Ct)).Granted);
        Assert.True((await governor.GetStatusAsync(SourceCode, Ct)).ProviderRejected);
    }

    /// <summary>
    /// A rejection must clamp the period even when no row exists for it yet — an UPDATE cannot
    /// change a row that is not there, so the clamp used to vanish silently.
    /// </summary>
    /// <remarks>
    /// Reachable when a request straddles a period boundary. <c>Used == 0</c> is the honest count,
    /// and "0 used, rejected" is the loudest drift signal the ledger has.
    /// </remarks>
    [Fact]
    public async Task Rejection_before_any_acquire_creates_a_clamped_window()
    {
        await using var scope = fixture.CreateScope(_clock);
        var governor = NewGovernor(scope);

        await governor.ReportProviderRejectionAsync(SourceCode, Ct);

        var status = await governor.GetStatusAsync(SourceCode, Ct);
        Assert.True(status.ProviderRejected);
        Assert.Equal(0, status.Used);
        Assert.False((await governor.AcquireAsync(SourceCode, Ct)).Granted);
    }

    /// <summary>
    /// A spent budget and a provider rejection need different operator responses, so the denial
    /// log has to name the cause it found (D-7).
    /// </summary>
    [Fact]
    public async Task Denial_after_provider_rejection_names_the_provider()
    {
        Limit(100);
        await using var scope = fixture.CreateScope(_clock);
        var logger = new ListAppLog<PostgresQuotaGovernor>();
        var governor = NewGovernor(scope, logger);

        await governor.ReportProviderRejectionAsync(SourceCode, Ct);
        Assert.False((await governor.AcquireAsync(SourceCode, Ct)).Granted);

        var denial = Assert.Single(logger.Entries, e => e.Details!.Contains("denied"));
        Assert.Equal("DeniedAfterRejection", denial.Action);
        Assert.Contains("rejected", denial.Details, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("no budget left", denial.Details, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The other half of the pair: without it, a denial that always said "rejected" would pass.
    /// </summary>
    [Fact]
    public async Task Denial_on_a_spent_budget_does_not_blame_the_provider()
    {
        Limit(1);
        await using var scope = fixture.CreateScope(_clock);
        var logger = new ListAppLog<PostgresQuotaGovernor>();
        var governor = NewGovernor(scope, logger);

        Assert.True((await governor.AcquireAsync(SourceCode, Ct)).Granted);
        Assert.False((await governor.AcquireAsync(SourceCode, Ct)).Granted);

        var denial = Assert.Single(logger.Entries, e => e.Details!.Contains("denied"));
        Assert.Contains("no budget left", denial.Details, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rejected", denial.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(QuotaPeriodKind.CalendarMonthUtc, "2026-07-15T12:00:00Z", "2026-08-01T00:00:00Z")]
    [InlineData(QuotaPeriodKind.CalendarMonthUtc, "2026-12-31T23:59:59Z", "2027-01-01T00:00:00Z")]
    public void ResolvePeriod_ends_the_period_at_the_expected_boundary(
        QuotaPeriodKind kind, string now, string expectedEnd)
    {
        var (_, _, endsAt) = PostgresQuotaGovernor.ResolvePeriod(kind, DateTimeOffset.Parse(now), anchor: null);
        Assert.Equal(DateTimeOffset.Parse(expectedEnd), endsAt);
    }

    [Theory]
    [InlineData("2026-07-01T00:00:00Z", "2026-07-01T00:00:00Z", "2026-07-31T00:00:00Z", "r30-2026-07-01")] // on the anchor
    [InlineData("2026-07-01T00:00:00Z", "2026-07-30T23:59:59Z", "2026-07-31T00:00:00Z", "r30-2026-07-01")] // last second of the first period
    [InlineData("2026-07-01T00:00:00Z", "2026-07-31T00:00:00Z", "2026-08-30T00:00:00Z", "r30-2026-07-31")] // exactly 30 days starts the next
    [InlineData("2026-07-01T00:00:00Z", "2026-06-30T12:00:00Z", "2026-07-01T00:00:00Z", "r30-2026-06-01")] // before the anchor floors, not truncates
    [InlineData("2026-07-01T14:37:00-04:00", "2026-07-31T18:36:59Z", "2026-07-31T18:37:00Z", "r30-2026-07-01")] // signup time of day, non-UTC offset
    [InlineData("2026-07-01T14:37:00-04:00", "2026-07-31T18:37:00Z", "2026-08-30T18:37:00Z", "r30-2026-07-31")]
    public void ResolvePeriod_rolls_every_thirty_days_from_the_anchor(
        string anchor, string now, string expectedEnd, string expectedKey)
    {
        var (key, _, endsAt) = PostgresQuotaGovernor.ResolvePeriod(
            QuotaPeriodKind.RollingThirtyDays, DateTimeOffset.Parse(now), DateTimeOffset.Parse(anchor));

        Assert.Equal(expectedKey, key);
        Assert.Equal(DateTimeOffset.Parse(expectedEnd), endsAt);
    }
}
