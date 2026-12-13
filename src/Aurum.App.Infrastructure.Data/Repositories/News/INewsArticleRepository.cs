using Aurum.App.DTOs.News;
using Aurum.App.Infrastructure.Data.Entities.News;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.News;

/// <summary>Reads and writes <c>news_articles</c>. Never shown to anyone else (D-29).</summary>
public interface INewsArticleRepository
{
    /// <summary>Which of <paramref name="urls"/> are stored already, under any feed. Compared as Postgres does: ordinal.</summary>
    Task<HashSet<string>> GetStoredUrlsAsync(IReadOnlyCollection<string> urls, CancellationToken ct = default);

    /// <summary>Saved by the caller's unit of work.</summary>
    void AddRange(IEnumerable<NewNewsArticle> articles);

    /// <summary>Articles published from <paramref name="from"/> to <paramref name="to"/>, both included. Newest first.</summary>
    Task<List<NewsArticleDto>> GetPublishedBetweenAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class NewsArticleRepository(AurumDbContext db) : INewsArticleRepository
{
    public async Task<HashSet<string>> GetStoredUrlsAsync(IReadOnlyCollection<string> urls, CancellationToken ct = default) =>
        (await db.NewsArticles.AsNoTracking()
            .Where(a => urls.Contains(a.Url))
            .Select(a => a.Url)
            .ToListAsync(ct))
        .ToHashSet(StringComparer.Ordinal);

    public void AddRange(IEnumerable<NewNewsArticle> articles) =>
        db.NewsArticles.AddRange(articles.Select(a => new NewsArticle
        {
            Source = a.Source,
            Title = a.Title,
            Url = a.Url,
            Extract = a.Extract,
            PublishedAt = a.PublishedAt,
        }));

    public Task<List<NewsArticleDto>> GetPublishedBetweenAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default) =>
        db.NewsArticles.AsNoTracking()
            .Where(a => a.PublishedAt >= from && a.PublishedAt <= to)
            .OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
            .Select(a => new NewsArticleDto(a.Id, a.Source, a.Title, a.Url, a.Extract, a.PublishedAt))
            .ToListAsync(ct);
}
