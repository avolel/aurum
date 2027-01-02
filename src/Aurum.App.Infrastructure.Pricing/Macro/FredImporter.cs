using Aurum.App.DTOs.Macro;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Macro;
using Aurum.App.Logging;

namespace Aurum.App.Infrastructure.Pricing.Macro;

/// <summary>
/// Saves one series' FRED rows into <c>macro_series</c> and <c>macro_observations</c>, and a release's
/// dates into <c>macro_releases</c>. Database only; the caller fetches.
/// </summary>
/// <remarks>
/// Loads, compares in C# and then upserts only the new and changed rows, rather than one raw upsert,
/// because a changed release value has to be logged with its old value (D-23). Safe only with one writer, which holds while the
/// app is single-instance and only <c>MacroPollingService</c>'s one loop calls this, BLS rows included.
/// </remarks>
internal sealed class FredImporter(IMacroRepository macro, IUnitOfWork unitOfWork, IAppLogService<FredImporter> logger)
{
    /// <returns>Rows inserted and updated, for the caller's log line.</returns>
    public async Task<(int Inserted, int Updated)> SaveAsync(
        FredSeries series, IReadOnlyList<FredObservation> rows, CancellationToken ct)
    {
        var dates = rows.Select(r => r.ObservedOn).ToList();
        var existing = (await macro.GetObservationsAsync(FredSeries.Provider, series.Code, dates, ct))
            .ToDictionary(o => o.ObservedOn);

        var changed = new List<MacroObservationValue>();
        int inserted = 0, updated = 0;
        foreach (var row in rows)
        {
            var value = new MacroObservationValue(row.ObservedOn, row.Value, ReleasedAt(series, row.ReleasedOn));

            if (!existing.TryGetValue(row.ObservedOn, out var stored))
            {
                changed.Add(value);
                inserted++;
                continue;
            }

            if (stored == value)
            {
                continue;
            }

            // A first published value should never change, except where FRED replaces BLS's
            // release-morning row (D-23). Market series are corrected routinely, so no warning.
            if (series.IsRelease && stored.Value != row.Value)
            {
                await logger.LogAsync(LogType.SystemLog,
                    "ReleaseValueChanged",
                    $"FRED's {series.Code} for {row.ObservedOn:yyyy-MM-dd} is {row.Value}; replacing stored {stored.Value}.",
                    level: LogLevel.Warning,
                    ct: ct);
            }

            changed.Add(value);
            updated++;
        }

        // Also creates the series on its first save, even with no rows.
        await macro.UpsertObservationsAsync(
            new NewMacroSeries(FredSeries.Provider, series.Code, series.Title, series.Units, series.Frequency), changed, ct);

        // ApplyAuditFields stamps CreatedAt/UpdatedAt from the injected TimeProvider.
        await unitOfWork.SaveChangesAsync(ct);
        return (inserted, updated);
    }

    /// <summary>
    /// Adds the release's dates that aren't stored yet to <c>macro_releases</c>. Never deletes, so a
    /// date FRED later moves stays behind.
    /// </summary>
    /// <returns>Rows inserted, for the caller's log line.</returns>
    public Task<int> SaveReleaseDatesAsync(
        FredRelease release, IReadOnlyList<DateOnly> dates, CancellationToken ct) =>
        SaveReleaseTimesAsync(release.Code, dates.Select(release.At).ToList(), ct);

    /// <summary>
    /// Adds the times not stored yet under <paramref name="code"/>. Used directly for the Fed's
    /// decisions (<see cref="FomcCalendar"/>), which have no <see cref="FredRelease"/>.
    /// </summary>
    /// <param name="times">UTC: Npgsql writes offset zero only.</param>
    /// <returns>Rows inserted, for the caller's log line.</returns>
    public async Task<int> SaveReleaseTimesAsync(
        string code, IReadOnlyList<DateTimeOffset> times, CancellationToken ct)
    {
        var added = await macro.AddMissingReleaseTimesAsync(code, times, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return added;
    }

    /// <summary>The series' release time on <paramref name="releasedOn"/>, in UTC. Null for market series.</summary>
    internal static DateTimeOffset? ReleasedAt(FredSeries series, DateOnly? releasedOn) =>
        releasedOn is { } day ? FredRelease.Of(series).At(day) : null;
}
