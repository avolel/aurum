using Aurum.App.SharedKernel.Constants;
using Aurum.App.SharedKernel.Entities;

namespace Aurum.App.Infrastructure.Data.Entities.Explanations;

/// <summary>
/// The explanation of one <see cref="Pricing.PriceMove"/>, and its place in the queue. A unique
/// index on <see cref="MoveId"/> keeps it to one per move (D-32). <c>CreatedAt</c> is when the move
/// was queued. Item 6 adds the rest of the columns.
/// </summary>
public class Explanation : AuditableEntity
{
    public long Id { get; set; }

    public long MoveId { get; set; }

    /// <summary>An <see cref="ExplanationStatus"/> value.</summary>
    public string Status { get; set; } = ExplanationStatus.Waiting;
}
