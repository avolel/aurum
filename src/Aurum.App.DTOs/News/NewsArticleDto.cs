namespace Aurum.App.DTOs.News;

/// <summary>A stored article, for the AI model's background. Never shown to anyone else (D-29).</summary>
/// <param name="Source">The feed's code.</param>
public sealed record NewsArticleDto(long Id, string Source, string Title, string Url, string? Extract, DateTimeOffset PublishedAt);
