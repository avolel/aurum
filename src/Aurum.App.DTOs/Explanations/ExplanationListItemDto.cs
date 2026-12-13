namespace Aurum.App.DTOs.Explanations;

/// <summary>One explanation in the list, with its move. Every field after <c>Status</c> but <c>QueuedAt</c> is null while Waiting.</summary>
/// <param name="Direction">A <c>PriceEventDirection</c> value.</param>
/// <param name="LargestDeltaPercent">The largest move among the move's events, signed like <paramref name="Direction"/>. A move has no size of its own.</param>
/// <param name="Status">An <c>ExplanationStatus</c> value.</param>
/// <param name="Reason">Why it is Failed or AwaitingConfirmation.</param>
/// <param name="MainCause">The main factor's cause, the name of a <c>Cause</c> enum value.</param>
/// <param name="Confidence">The main cause's confidence, 0 to 100.</param>
/// <param name="QueuedAt">The row's <c>CreatedAt</c>: when the move was queued. The list is ordered by it.</param>
/// <param name="FinishedAt">When the row left Waiting.</param>
public sealed record ExplanationListItemDto(
    long Id,
    string Symbol,
    string Direction,
    DateTimeOffset MoveStartedAt,
    DateTimeOffset MoveLastEventAt,
    decimal? LargestDeltaPercent,
    string Status,
    string? Reason,
    string? MainCause,
    int? Confidence,
    int? CheckScore,
    string? Summary,
    DateTimeOffset QueuedAt,
    DateTimeOffset? FinishedAt);
