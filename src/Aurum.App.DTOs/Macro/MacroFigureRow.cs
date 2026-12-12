namespace Aurum.App.DTOs.Macro;

/// <summary>
/// One series' newest stored figure. The snapshot query adds <c>AgeDays</c> to it to build
/// <see cref="MacroFigureDto"/>.
/// </summary>
public sealed record MacroFigureRow(
    string Code,
    string Title,
    string? Units,
    decimal Value,
    DateOnly ObservedOn,
    DateTimeOffset? ReleasedAt);
