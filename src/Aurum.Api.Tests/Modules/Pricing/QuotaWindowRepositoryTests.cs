using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.Quota;
using Aurum.App.Infrastructure.Data.Repositories.Quota;
using Microsoft.EntityFrameworkCore;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// D-7, "Authoritative clock": the rows the quota SQL writes carry the caller's time, never
/// <c>now()</c>. The budget rules themselves are tested through the governor (<c>QuotaGovernorTests</c>).
/// </summary>
[Collection(PostgresCollection.Name)]
public class QuotaWindowRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    // Far from the database's own clock, so now() would show up as a mismatch.
    private static readonly DateTimeOffset Now = new(2026, 7, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly QuotaPeriod Period = new(
        "test-source", "2026-07", new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero), RequestLimit: 100);

    public Task InitializeAsync() => fixture.ClearAsync("api_quota_windows");

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Acquire_then_clamp_stamp_the_row_with_the_given_time()
    {
        await using (var db = fixture.CreateDbContext())
        {
            var windows = new QuotaWindowRepository(db);
            Assert.Equal(99, await windows.TryAcquireAsync(Period, Now, Ct));
            await windows.ClampAsync(Period, Now.AddMinutes(5), Ct);
        }

        await using var check = fixture.CreateDbContext();
        var row = await check.ApiQuotaWindows.AsNoTracking().SingleAsync(Ct);
        Assert.Equal((Now, Now.AddMinutes(5), Now.AddMinutes(5)), (row.CreatedAt, row.UpdatedAt, row.ProviderRejectedAt));
    }

    [Fact]
    public async Task Get_returns_the_stored_row_or_null()
    {
        await using var db = fixture.CreateDbContext();
        var windows = new QuotaWindowRepository(db);
        Assert.Null(await windows.GetAsync(Period.SourceCode, Period.PeriodKey, Ct));

        await windows.TryAcquireAsync(Period, Now, Ct);

        Assert.Equal(new QuotaWindowDto(1, 100, Period.EndsAt, ProviderRejected: false),
            await windows.GetAsync(Period.SourceCode, Period.PeriodKey, Ct));
    }
}
