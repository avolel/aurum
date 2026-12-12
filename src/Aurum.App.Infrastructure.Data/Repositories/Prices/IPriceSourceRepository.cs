using Aurum.App.DTOs.Prices;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Prices;

/// <summary>Reads and writes <c>price_sources</c>.</summary>
public interface IPriceSourceRepository
{
    Task<List<PriceSourceRow>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Stamps each source's last success, or its last failure and reason, at <paramref name="at"/>.
    /// Saved by the caller's unit of work. A code with no row is skipped.
    /// </summary>
    /// <remarks>
    /// Success leaves the last failure in place; compare <c>LastFailureAt</c> with
    /// <c>LastSuccessAt</c> to tell current from past.
    /// </remarks>
    Task RecordAttemptsAsync(IReadOnlyList<PriceSourceAttempt> attempts, DateTimeOffset at, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class PriceSourceRepository(AurumDbContext db) : IPriceSourceRepository
{
    public Task<List<PriceSourceRow>> GetAllAsync(CancellationToken ct = default) =>
        db.PriceSources.AsNoTracking()
            .Select(s => new PriceSourceRow(s.Code, s.DisplayName, s.LastSuccessAt, s.LastFailureAt, s.LastFailureReason))
            .ToListAsync(ct);

    public async Task RecordAttemptsAsync(
        IReadOnlyList<PriceSourceAttempt> attempts, DateTimeOffset at, CancellationToken ct = default)
    {
        var codes = attempts.Select(a => a.SourceCode).ToList();

        // One query per poll, not one per attempt. Tracked: the caller's save writes the stamps, in
        // the same SaveChanges as the poll's tick.
        var rows = await db.PriceSources
            .Where(source => codes.Contains(source.Code))
            .ToDictionaryAsync(source => source.Code, ct);

        foreach (var attempt in attempts)
        {
            if (!rows.TryGetValue(attempt.SourceCode, out var row))
            {
                continue;
            }

            if (attempt.Succeeded)
            {
                row.LastSuccessAt = at;
            }
            else
            {
                row.LastFailureAt = at;
                row.LastFailureReason = attempt.FailureReason;
            }
        }
    }
}
