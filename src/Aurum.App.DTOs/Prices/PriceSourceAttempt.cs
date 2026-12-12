namespace Aurum.App.DTOs.Prices;

/// <summary>One poll's outcome for one source, as <c>price_sources</c> records it.</summary>
/// <param name="FailureReason">Null when <paramref name="Succeeded"/>.</param>
public sealed record PriceSourceAttempt(string SourceCode, bool Succeeded, string? FailureReason);
