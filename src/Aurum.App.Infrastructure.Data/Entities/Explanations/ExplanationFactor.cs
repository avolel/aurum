using Aurum.App.SharedKernel.Entities;

namespace Aurum.App.Infrastructure.Data.Entities.Explanations;

/// <summary>One cause of a move. Exactly one per explanation has <see cref="IsMain"/> set.</summary>
public class ExplanationFactor : AuditableEntity
{
    public long Id { get; set; }

    public long ExplanationId { get; set; }

    /// <summary>The name of a <c>Cause</c> enum value, as the model answered it (D-30).</summary>
    public string Cause { get; set; } = "";

    /// <summary>0 to 100.</summary>
    public int Confidence { get; set; }

    public bool IsMain { get; set; }
}
