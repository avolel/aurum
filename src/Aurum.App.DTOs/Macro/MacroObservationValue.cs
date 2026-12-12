namespace Aurum.App.DTOs.Macro;

/// <summary>One series' figure for one date, as stored or as it is to be stored.</summary>
/// <param name="ReleasedAt">Null for market series.</param>
public sealed record MacroObservationValue(DateOnly ObservedOn, decimal? Value, DateTimeOffset? ReleasedAt);
