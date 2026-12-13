using Aurum.App.DTOs.News;

namespace Aurum.App.Application.Explanations;

/// <summary>What the Write prompt is given about one move, cut to fit the budget.</summary>
/// <param name="NumberedArticles">The articles kept, in number order: article [n] is item n - 1.</param>
/// <param name="Cut">One line per section that lost items, e.g. "news: 12 of 40 cut". Empty when nothing was cut.</param>
public sealed record Background(string Text, IReadOnlyList<NewsArticleDto> NumberedArticles, IReadOnlyList<string> Cut);

/// <summary>The time ranges a move's background is read from (decision 4). All count from <c>StartedAt</c>.</summary>
/// <param name="To">Detection: the explanation's <c>CreatedAt</c>. Both ends of each range are included.</param>
/// <param name="SnapshotAsOf">The <c>AsOf</c> for <c>GetMacroSnapshotQuery</c>.</param>
public sealed record BackgroundWindows(
    DateTimeOffset NewsFrom, DateTimeOffset ReleasesFrom, DateTimeOffset To, DateTimeOffset SnapshotAsOf);
