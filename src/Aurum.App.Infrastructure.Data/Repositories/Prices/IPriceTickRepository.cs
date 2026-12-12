using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Entities.Pricing;

namespace Aurum.App.Infrastructure.Data.Repositories.Prices;

/// <summary>Reads and writes <c>price_ticks</c>.</summary>
public interface IPriceTickRepository
{
    /// <summary>Saved by the caller's unit of work.</summary>
    void AddRange(params NewPriceTick[] ticks);
}

/// <inheritdoc />
public sealed class PriceTickRepository(AurumDbContext db) : IPriceTickRepository
{
    public void AddRange(params NewPriceTick[] ticks) =>
        db.PriceTicks.AddRange(ticks.Select(t => new PriceTick
        {
            Symbol = t.Symbol,
            ObservedAt = t.ObservedAt,
            ReceivedAt = t.ReceivedAt,
            Mid = t.Mid,
            Bid = t.Bid,
            Ask = t.Ask,
            SourceCode = t.SourceCode,
        }));
}
