namespace Aurum.App.DTOs.Explanations;

/// <summary>A queued explanation, as the worker picks it up.</summary>
/// <param name="QueuedAt">The row's <c>CreatedAt</c>: when the move was detected.</param>
public sealed record WaitingExplanation(long Id, long MoveId, int Attempts, DateTimeOffset QueuedAt);
