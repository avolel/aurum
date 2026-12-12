namespace Aurum.App.DTOs.News;

/// <summary>An article to store. Never shown to anyone else (D-29).</summary>
/// <param name="Source">The feed's code.</param>
public sealed record NewNewsArticle(string Source, string Title, string Url, string? Extract, DateTimeOffset PublishedAt);
