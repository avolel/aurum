namespace Aurum.App.Infrastructure.Pricing.News;

public sealed class NewsPollingOptions
{
    public const string SectionName = "News:Polling";

    // 5 minutes: a move is explained soon after it is noticed, so the news must be fresh. It also
    // leaves a wide margin before an article falls off Investing.com's 10-item feed unread (D-29).
    public TimeSpan Interval { get; set; }
}
