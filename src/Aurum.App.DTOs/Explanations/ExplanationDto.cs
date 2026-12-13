namespace Aurum.App.DTOs.Explanations;

/// <summary>
/// One explanation in full: the list item's fields, then its factors, sources and the settings of
/// the run. Flat, so the app's TypeScript interface stays simple. The saved prompts and raw answers
/// are left out (D-37).
/// </summary>
/// <param name="SourceCount">How many articles it cites, filled for every caller.</param>
/// <param name="Factors">Main cause first.</param>
/// <param name="Sources">In cited order. Empty unless the caller is an Admin (D-29, D-37).</param>
public sealed record ExplanationDto(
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
    DateTimeOffset? FinishedAt,
    int Attempts,
    string? Model,
    string? ModelDigest,
    string? OllamaVersion,
    string? ExplainPromptVersion,
    string? CheckPromptVersion,
    double? Temperature,
    int? Seed,
    int? ContextWindow,
    int SourceCount,
    IReadOnlyList<ExplanationFactorDto> Factors,
    IReadOnlyList<ExplanationSourceDto> Sources);

/// <param name="Cause">The name of a <c>Cause</c> enum value.</param>
/// <param name="Confidence">0 to 100.</param>
public sealed record ExplanationFactorDto(string Cause, int Confidence, bool IsMain);

/// <summary>A news article the explanation cites.</summary>
/// <param name="Position">The order the model cited it in, from 1.</param>
/// <param name="Source">The feed's code, e.g. <c>fxstreet</c>.</param>
public sealed record ExplanationSourceDto(int Position, string Title, string Url, string Source, DateTimeOffset PublishedAt);
