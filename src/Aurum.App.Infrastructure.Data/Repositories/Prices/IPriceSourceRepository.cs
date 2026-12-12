using Aurum.App.DTOs.Prices;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Prices;

/// <summary>Reads and writes <c>price_sources</c>.</summary>
public interface IPriceSourceRepository
{
    Task<List<PriceSourceRow>> GetAllAsync(CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class PriceSourceRepository(AurumDbContext db) : IPriceSourceRepository
{
    public Task<List<PriceSourceRow>> GetAllAsync(CancellationToken ct = default) =>
        db.PriceSources.AsNoTracking()
            .Select(s => new PriceSourceRow(s.Code, s.DisplayName, s.LastSuccessAt, s.LastFailureAt, s.LastFailureReason))
            .ToListAsync(ct);
}
