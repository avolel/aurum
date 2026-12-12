using Aurum.App.SharedKernel.Constants;
using Aurum.App.SharedKernel.Entities;

namespace Aurum.App.Infrastructure.Data.Entities.Explanations;

/// <summary>
/// The explanation of one <see cref="Pricing.PriceMove"/>, and its place in the queue. A unique
/// index on <see cref="MoveId"/> keeps it to one per move (D-32). <c>CreatedAt</c> is when the move
/// was queued. Every column after <see cref="Attempts"/> is null while the row is waiting.
/// </summary>
public class Explanation : AuditableEntity
{
    public long Id { get; set; }

    public long MoveId { get; set; }

    /// <summary>An <see cref="ExplanationStatus"/> value.</summary>
    public string Status { get; set; } = ExplanationStatus.Waiting;

    /// <summary>Attempts started. Saved before each attempt's work, so a crash still uses one up.</summary>
    public int Attempts { get; set; }

    /// <summary>Why the row is Failed or AwaitingConfirmation.</summary>
    public string? Reason { get; set; }

    public string? Summary { get; set; }

    /// <summary>The main cause's confidence, 0 to 100.</summary>
    public int? Confidence { get; set; }

    public int? CheckScore { get; set; }

    // What produced the answer, so the run can be repeated.
    public string? Model { get; set; }
    public string? ModelDigest { get; set; }
    public string? OllamaVersion { get; set; }
    public string? ExplainPromptVersion { get; set; }
    public string? CheckPromptVersion { get; set; }
    public double? Temperature { get; set; }
    public int? Seed { get; set; }
    public int? ContextWindow { get; set; }
    public string? WritePrompt { get; set; }
    public string? CheckPrompt { get; set; }
    public string? WriteAnswerJson { get; set; }
    public string? CheckAnswerJson { get; set; }

    /// <summary>When the row left Waiting.</summary>
    public DateTimeOffset? FinishedAt { get; set; }
}
