namespace Aurum.App.DTOs.Macro;

/// <summary>One <c>macro_releases</c> row: a release, or a Fed decision, and when it is due.</summary>
public sealed record MacroReleaseRow(string ReleaseCode, DateTimeOffset ScheduledAt);
