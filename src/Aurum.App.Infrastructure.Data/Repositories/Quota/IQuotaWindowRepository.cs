using Aurum.App.DTOs.Quota;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Aurum.App.Infrastructure.Data.Repositories.Quota;

/// <summary>
/// Reads and writes <c>api_quota_windows</c>: one row per (source, accounting period), and the row
/// itself is the bucket (D-7).
/// </summary>
/// <remarks>
/// <para>Do not rewrite acquire in EF. Load, decide, save leaves a gap between check and increment.
/// <see cref="TryAcquireAsync"/> does both in one <c>INSERT … ON CONFLICT DO UPDATE … WHERE … RETURNING</c>:
/// Postgres re-reads the row under a lock, which is the whole concurrency guarantee. The unique
/// index on (SourceCode, PeriodKey) is what makes <c>ON CONFLICT</c> fire.</para>
/// <para>A new period is a new key, so rollover needs no job. Timestamps come from the caller's
/// <c>now</c>, never <c>now()</c>.</para>
/// </remarks>
public interface IQuotaWindowRepository
{
    /// <summary>
    /// Counts one request against the period, creating its row if needed. Returns the requests left,
    /// or null when the budget is spent or the provider has refused this period: that is the denial.
    /// </summary>
    Task<int?> TryAcquireAsync(QuotaPeriod period, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Marks the period refused by the provider, creating its row if needed. Keeps the first refusal's time.</summary>
    Task ClampAsync(QuotaPeriod period, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>The period's stored row, or null when nothing has been counted in it yet.</summary>
    Task<QuotaWindowDto?> GetAsync(string sourceCode, string periodKey, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class QuotaWindowRepository(AurumDbContext db) : IQuotaWindowRepository
{
    private const string AcquireSql = """
    INSERT INTO api_quota_windows
        ("SourceCode", "PeriodKey", "PeriodStartsAt", "PeriodEndsAt",
         "RequestLimit", "RequestsUsed", "CreatedAt", "UpdatedAt")
    VALUES (@code, @period, @startsAt, @endsAt, @limit, 1, @now, @now)
    ON CONFLICT ("SourceCode", "PeriodKey") DO UPDATE
       SET "RequestsUsed" = api_quota_windows."RequestsUsed" + 1,
           "UpdatedAt"    = @now
     WHERE api_quota_windows."RequestsUsed" < api_quota_windows."RequestLimit"
       AND api_quota_windows."ProviderRejectedAt" IS NULL
    RETURNING "RequestLimit" - "RequestsUsed";
    """;

    // An upsert, because the period may have no row yet. RequestsUsed stays the honest count; the
    // clamp is ProviderRejectedAt. COALESCE keeps the first rejection's time.
    private const string ClampSql = """
    INSERT INTO api_quota_windows
        ("SourceCode", "PeriodKey", "PeriodStartsAt", "PeriodEndsAt",
         "RequestLimit", "RequestsUsed", "ProviderRejectedAt", "CreatedAt", "UpdatedAt")
    VALUES (@code, @period, @startsAt, @endsAt, @limit, 0, @now, @now, @now)
    ON CONFLICT ("SourceCode", "PeriodKey") DO UPDATE
       SET "ProviderRejectedAt" = COALESCE(api_quota_windows."ProviderRejectedAt", @now),
           "UpdatedAt"          = @now;
    """;

    public async Task<int?> TryAcquireAsync(QuotaPeriod period, DateTimeOffset now, CancellationToken ct = default)
    {
        var connection = db.Database.GetDbConnection();

        await using var command = connection.CreateCommand();
        command.CommandText = AcquireSql;

        // Join EF's open transaction, or this runs outside it on the same connection.
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.Parameters.AddRange(Parameters(period, now));

        // EF counts explicit opens, so this pairs safely with CloseConnectionAsync.
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            // Null when no row came back: that is the denial.
            return await command.ExecuteScalarAsync(ct) as int?;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    // No result to read back, so ExecuteSqlRawAsync is enough here.
    public Task ClampAsync(QuotaPeriod period, DateTimeOffset now, CancellationToken ct = default) =>
        db.Database.ExecuteSqlRawAsync(ClampSql, Parameters(period, now), ct);

    public Task<QuotaWindowDto?> GetAsync(string sourceCode, string periodKey, CancellationToken ct = default) =>
        db.ApiQuotaWindows.AsNoTracking()
            .Where(w => w.SourceCode == sourceCode && w.PeriodKey == periodKey)
            .Select(w => new QuotaWindowDto(w.RequestsUsed, w.RequestLimit, w.PeriodEndsAt, w.ProviderRejectedAt != null))
            .SingleOrDefaultAsync(ct);

    private static NpgsqlParameter[] Parameters(QuotaPeriod period, DateTimeOffset now) =>
    [
        new("code", period.SourceCode),
        new("period", period.PeriodKey),
        new("startsAt", period.StartsAt),
        new("endsAt", period.EndsAt),
        new("limit", period.RequestLimit),
        new("now", now),
    ];
}
