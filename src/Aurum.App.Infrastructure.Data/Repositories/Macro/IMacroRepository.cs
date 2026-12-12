using Aurum.App.DTOs.Macro;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Macro;

/// <summary>Reads and writes <c>macro_series</c> and <c>macro_observations</c>.</summary>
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
}
