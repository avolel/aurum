using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Macro;

/// <summary>Reads and writes <c>macro_series</c> and <c>macro_observations</c>.</summary>
public interface IMacroRepository
{
    /// <summary>How many of <paramref name="provider"/>'s series have a figure dated before <paramref name="before"/>.</summary>
    Task<int> CountSeriesObservedBeforeAsync(string provider, DateOnly before, CancellationToken ct = default);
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
}
