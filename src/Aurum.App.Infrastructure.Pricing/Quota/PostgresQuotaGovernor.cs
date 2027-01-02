using System.Globalization;
using Aurum.App.DTOs.Quota;
using Aurum.App.Infrastructure.Data.Repositories.Quota;
using Aurum.App.Logging;
using Microsoft.Extensions.Options;

namespace Aurum.App.Infrastructure.Pricing.Quota;

/// <summary>
/// Durable request budget backed by Postgres: one <c>api_quota_windows</c> row per (source,
/// accounting period), and the row itself is the bucket. The SQL is in
/// <see cref="IQuotaWindowRepository"/>; this class works out the period and logs (D-7, D-9).
/// </summary>
/// <remarks>
/// A granted acquire is a returned count; a denial is none (spent, or provider rejected). Timestamps
/// come from the injected clock, never <c>now()</c>.
/// </remarks>
public class PostgresQuotaGovernor(
    IQuotaWindowRepository windows,
    TimeProvider clock,
    IAppLogService<PostgresQuotaGovernor> logger,
    IOptions<PriceSourcesOptions> sources) : IQuotaGovernor
{
    public async Task<QuotaLease> AcquireAsync(string sourceCode, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var period = GetCurrentPeriod(sourceCode, now);

        var remaining = await windows.TryAcquireAsync(period, now, ct);

        if (remaining is not null)
            return new QuotaLease(Granted: true, Remaining: remaining.Value, ResetsAt: period.EndsAt);

        // Read back only to log the cause. Outside the atomic statement, so it can be stale:
        // nothing may branch on it (D-7).
        var status = await GetStatusAsync(sourceCode, ct);
        if (status.ProviderRejected)
        {
            await logger.LogAsync(LogType.SystemLog,
                "DeniedAfterRejection",
                $"{sourceCode} denied: provider rejected us earlier in period {period.PeriodKey}; budget clamped until {period.EndsAt:O}.",
                level: LogLevel.Information,
                ct: ct
            );
        }
        else
        {
            await logger.LogAsync(LogType.SystemLog,
                "BudgetExhausted",
                $"{sourceCode} denied: no budget left in period {period.PeriodKey} ({status.Used}/{status.Limit}); resets at {period.EndsAt:O}.",
                level: LogLevel.Information,
                ct: ct
            );
        }
        return new QuotaLease(Granted: false, Remaining: 0, ResetsAt: period.EndsAt);
    }

    public Task ReportProviderRejectionAsync(string sourceCode, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return windows.ClampAsync(GetCurrentPeriod(sourceCode, now), now, ct);
    }

    public async Task<QuotaStatus> GetStatusAsync(string sourceCode, CancellationToken ct)
    {
        var period = GetCurrentPeriod(sourceCode, clock.GetUtcNow());

        var row = await windows.GetAsync(sourceCode, period.PeriodKey, ct);

        if (row is null)
        {
            return new QuotaStatus(
                Used: 0,
                Limit: period.RequestLimit,
                ResetsAt: period.EndsAt,
                ProviderRejected: false);
        }

        return new QuotaStatus(
            Used: row.RequestsUsed,
            Limit: row.RequestLimit,
            ResetsAt: row.PeriodEndsAt,
            ProviderRejected: row.ProviderRejected);
    }

    /// <summary>
    /// Resolves the accounting period and budget from the source's own configuration (D-9).
    /// </summary>
    private QuotaPeriod GetCurrentPeriod(string sourceCode, DateTimeOffset now)
    {
        var options = sources.Value.RequireByCode(sourceCode);

        var (periodKey, startsAt, endsAt) = ResolvePeriod(options.QuotaPeriod, now, options.PeriodAnchor);
        return new QuotaPeriod(sourceCode, periodKey, startsAt, endsAt, options.MonthlyRequestLimit);
    }

    /// <summary>
    /// Maps a moment to the provider's accounting period. Opaque to callers; only equality and
    /// the period's end instant matter.
    /// </summary>
    internal static (string PeriodKey, DateTimeOffset StartsAt, DateTimeOffset EndsAt) ResolvePeriod(
        QuotaPeriodKind kind,
        DateTimeOffset now,
        DateTimeOffset? anchor)
    {
        var utc = now.ToUniversalTime();
        switch (kind)
        {
            case QuotaPeriodKind.CalendarMonthUtc:
                {
                    var startsAt = new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero);
                    var endsAt = startsAt.AddMonths(1);
                    return (startsAt.ToString("yyyy-MM", CultureInfo.InvariantCulture), startsAt, endsAt);
                }
            case QuotaPeriodKind.RollingThirtyDays:
                {
                    var start = (anchor ?? throw new ArgumentNullException(
                       nameof(anchor), $"{kind} requires a per-source anchor date.")).ToUniversalTime();
                    var periodDays = 30;
                    var index = (long)Math.Floor((utc - start).TotalDays / periodDays);
                    var startsAt = start.AddDays(index * periodDays);
                    return ($"r30-{startsAt:yyyy-MM-dd}", startsAt, startsAt.AddDays(periodDays));
                }
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown period kind");
        }
    }
}
