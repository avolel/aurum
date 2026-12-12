using Aurum.App.DTOs.Macro;
using Aurum.App.Infrastructure.Data.Entities.Macro;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Macro;

/// <summary>Reads and writes <c>macro_series</c>, <c>macro_observations</c> and <c>macro_releases</c>.</summary>
public interface IMacroRepository
{
    /// <summary>How many of <paramref name="provider"/>'s series have a figure dated before <paramref name="before"/>.</summary>
    Task<int> CountSeriesObservedBeforeAsync(string provider, DateOnly before, CancellationToken ct = default);

    /// <summary>
    /// For each of <paramref name="provider"/>'s series, the figure with the latest <c>ObservedOn</c>
    /// among those with a value that pass its filter: a series in <paramref name="releaseCodes"/>
    /// needs <c>ReleasedAt &lt;= releasedBy</c>, one in <paramref name="marketCodes"/> needs
    /// <c>ObservedOn &lt; observedBefore</c>. A series with no such figure is left out. In no order.
    /// </summary>
    Task<List<MacroFigureRow>> GetLatestFiguresAsync(
        string provider,
        IReadOnlyCollection<string> releaseCodes, DateTimeOffset releasedBy,
        IReadOnlyCollection<string> marketCodes, DateOnly observedBefore,
        CancellationToken ct = default);

    /// <summary>The series' newest <c>ObservedOn</c>, or null when it has no figures.</summary>
    Task<DateOnly?> GetNewestObservedOnAsync(string provider, string code, CancellationToken ct = default);

    /// <summary>The series' stored figures on <paramref name="dates"/>. Empty when the series isn't stored.</summary>
    Task<List<MacroObservationValue>> GetObservationsAsync(
        string provider, string code, IReadOnlyCollection<DateOnly> dates, CancellationToken ct = default);

    /// <summary>
    /// Creates the series if it isn't stored, then inserts each figure, or overwrites the one stored
    /// for its date. Saved by the caller's unit of work.
    /// </summary>
    Task UpsertObservationsAsync(
        NewMacroSeries series, IReadOnlyList<MacroObservationValue> rows, CancellationToken ct = default);

    /// <summary>
    /// Adds the times not stored yet under <paramref name="releaseCode"/> and returns how many. Never
    /// deletes. Saved by the caller's unit of work.
    /// </summary>
    /// <param name="times">UTC: Npgsql writes offset zero only.</param>
    Task<int> AddMissingReleaseTimesAsync(
        string releaseCode, IReadOnlyList<DateTimeOffset> times, CancellationToken ct = default);

    /// <summary>Every calendar row scheduled after <paramref name="after"/>, in no order.</summary>
    Task<List<MacroReleaseRow>> GetReleasesAfterAsync(DateTimeOffset after, CancellationToken ct = default);

    /// <summary>
    /// Every calendar row, Fed decisions included, scheduled from <paramref name="from"/> to
    /// <paramref name="to"/>, both included. Oldest first.
    /// </summary>
    Task<List<MacroReleaseRow>> GetReleasesBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);

    /// <summary>
    /// Every figure with a value whose <c>ReleasedAt</c> is from <paramref name="from"/> to
    /// <paramref name="to"/>, both included, over all providers. Oldest release first. Market series
    /// have no <c>ReleasedAt</c>, so never appear.
    /// </summary>
    Task<List<MacroFigureRow>> GetReleasedBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class MacroRepository(AurumDbContext db) : IMacroRepository
{
    public Task<int> CountSeriesObservedBeforeAsync(string provider, DateOnly before, CancellationToken ct = default) =>
        db.MacroObservations.AsNoTracking()
            .Where(o => o.Series.Provider == provider && o.ObservedOn < before)
            .Select(o => o.Series.Code)
            .Distinct()
            .CountAsync(ct);

    public async Task<List<MacroFigureRow>> GetLatestFiguresAsync(
        string provider,
        IReadOnlyCollection<string> releaseCodes, DateTimeOffset releasedBy,
        IReadOnlyCollection<string> marketCodes, DateOnly observedBefore,
        CancellationToken ct = default)
    {
        // An anonymous type inside the GroupBy, as EF can translate it there; the record is built after.
        var rows = await db.MacroObservations.AsNoTracking()
            .Where(o => o.Value != null && o.Series.Provider == provider)
            .Where(o => (releaseCodes.Contains(o.Series.Code) && o.ReleasedAt <= releasedBy)
                        || (marketCodes.Contains(o.Series.Code) && o.ObservedOn < observedBefore))
            .GroupBy(o => o.Series.Code)
            .Select(g => g
                .OrderByDescending(o => o.ObservedOn)
                .Select(o => new { o.Series.Code, o.Series.Title, o.Series.Units, Value = o.Value!.Value, o.ObservedOn, o.ReleasedAt })
                .First())
            .ToListAsync(ct);

        return rows.Select(r => new MacroFigureRow(r.Code, r.Title, r.Units, r.Value, r.ObservedOn, r.ReleasedAt)).ToList();
    }

    public Task<DateOnly?> GetNewestObservedOnAsync(string provider, string code, CancellationToken ct = default) =>
        db.MacroObservations.AsNoTracking()
            .Where(o => o.Series.Provider == provider && o.Series.Code == code)
            .MaxAsync(o => (DateOnly?)o.ObservedOn, ct);

    public Task<List<MacroObservationValue>> GetObservationsAsync(
        string provider, string code, IReadOnlyCollection<DateOnly> dates, CancellationToken ct = default) =>
        db.MacroObservations.AsNoTracking()
            .Where(o => o.Series.Provider == provider && o.Series.Code == code && dates.Contains(o.ObservedOn))
            .Select(o => new MacroObservationValue(o.ObservedOn, o.Value, o.ReleasedAt))
            .ToListAsync(ct);

    public async Task UpsertObservationsAsync(
        NewMacroSeries series, IReadOnlyList<MacroObservationValue> rows, CancellationToken ct = default)
    {
        var seriesRow = await db.MacroSeries
            .SingleOrDefaultAsync(s => s.Provider == series.Provider && s.Code == series.Code, ct);

        if (seriesRow is null)
        {
            seriesRow = new MacroSeries
            {
                Provider = series.Provider,
                Code = series.Code,
                Title = series.Title,
                Units = series.Units,
                Frequency = series.Frequency,
            };
            db.MacroSeries.Add(seriesRow);
        }

        // Tracked: changed rows are updated in place by the caller's save.
        var dates = rows.Select(r => r.ObservedOn).ToList();
        var existing = seriesRow.Id == 0
            ? []
            : await db.MacroObservations
                .Where(o => o.MacroSeriesId == seriesRow.Id && dates.Contains(o.ObservedOn))
                .ToDictionaryAsync(o => o.ObservedOn, ct);

        foreach (var row in rows)
        {
            if (existing.TryGetValue(row.ObservedOn, out var stored))
            {
                stored.Value = row.Value;
                stored.ReleasedAt = row.ReleasedAt;
            }
            else
            {
                seriesRow.Observations.Add(new MacroObservation
                {
                    ObservedOn = row.ObservedOn,
                    Value = row.Value,
                    ReleasedAt = row.ReleasedAt,
                });
            }
        }
    }

    public async Task<int> AddMissingReleaseTimesAsync(
        string releaseCode, IReadOnlyList<DateTimeOffset> times, CancellationToken ct = default)
    {
        var stored = await db.MacroReleases.AsNoTracking()
            .Where(r => r.ReleaseCode == releaseCode && times.Contains(r.ScheduledAt))
            .Select(r => r.ScheduledAt)
            .ToListAsync(ct);

        var added = times.Except(stored).ToList();
        db.MacroReleases.AddRange(added.Select(t => new MacroRelease { ReleaseCode = releaseCode, ScheduledAt = t }));
        return added.Count;
    }

    public Task<List<MacroReleaseRow>> GetReleasesAfterAsync(DateTimeOffset after, CancellationToken ct = default) =>
        db.MacroReleases.AsNoTracking()
            .Where(r => r.ScheduledAt > after)
            .Select(r => new MacroReleaseRow(r.ReleaseCode, r.ScheduledAt))
            .ToListAsync(ct);

    public Task<List<MacroReleaseRow>> GetReleasesBetweenAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        db.MacroReleases.AsNoTracking()
            .Where(r => r.ScheduledAt >= from && r.ScheduledAt <= to)
            .OrderBy(r => r.ScheduledAt).ThenBy(r => r.ReleaseCode)
            .Select(r => new MacroReleaseRow(r.ReleaseCode, r.ScheduledAt))
            .ToListAsync(ct);

    public Task<List<MacroFigureRow>> GetReleasedBetweenAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        db.MacroObservations.AsNoTracking()
            .Where(o => o.Value != null && o.ReleasedAt >= from && o.ReleasedAt <= to)
            .OrderBy(o => o.ReleasedAt).ThenBy(o => o.Series.Code)
            .Select(o => new MacroFigureRow(o.Series.Code, o.Series.Title, o.Series.Units, o.Value!.Value, o.ObservedOn, o.ReleasedAt))
            .ToListAsync(ct);
}
