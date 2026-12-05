using Aurum.App.SharedKernel.Constants;
using Aurum.App.SharedKernel.Entities;

namespace Aurum.App.Infrastructure.Data.Entities.Pricing;

/// <summary>
/// One real price move: the <see cref="PriceEvent"/> rows of one symbol and direction that belong
/// together (D-32). Item 6 explains moves, not events. There is no "closed" column: a move is
/// closed when no event can join it any more.
/// </summary>
public class PriceMove : AuditableEntity
{
    public long Id { get; set; }

    public string Symbol { get; set; } = SupportedSymbol.Gold;

    /// <summary>A <see cref="PriceEventDirection"/> value.</summary>
    public string Direction { get; set; } = null!;

    /// <summary>The earliest <c>WindowStartedAt</c> of its events.</summary>
    public DateTimeOffset StartedAt { get; set; }

    /// <summary>The <c>WindowEndedAt</c> of the event that opened it.</summary>
    public DateTimeOffset FirstEventAt { get; set; }

    /// <summary>The latest <c>WindowEndedAt</c> that joined it.</summary>
    public DateTimeOffset LastEventAt { get; set; }
}
