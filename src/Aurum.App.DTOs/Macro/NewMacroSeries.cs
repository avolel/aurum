namespace Aurum.App.DTOs.Macro;

/// <summary>A series to create if it isn't stored yet.</summary>
public sealed record NewMacroSeries(string Provider, string Code, string Title, string? Units, string? Frequency);
