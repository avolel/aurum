using Aurum.App.SharedKernel.Entities;

namespace Aurum.App.Infrastructure.Data.Entities.Explanations;

/// <summary>
/// A news article an explanation cites. Only the article's Id is stored: the title and link are
/// read from <c>news_articles</c>.
/// </summary>
public class ExplanationSource : AuditableEntity
{
    public long Id { get; set; }

    public long ExplanationId { get; set; }

    public long NewsArticleId { get; set; }

    /// <summary>The order the model cited it in, from 1.</summary>
    public int Position { get; set; }
}
