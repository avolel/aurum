using Aurum.App.Infrastructure.Pricing.Jobs;
using Aurum.App.Infrastructure.Pricing.News;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.ServiceRegistration;

public static class NewsRegistration
{
    /// <summary>The RSS client, the importer and the poller.</summary>
    public static IServiceCollection AddAurumNews(this IServiceCollection services)
    {
        services.AddOptions<NewsPollingOptions>()
            .BindConfiguration(NewsPollingOptions.SectionName)
            .Validate(
                o => o.Interval > TimeSpan.Zero,
                $"{NewsPollingOptions.SectionName}:Interval must be set to a positive interval.")
            .ValidateOnStart();

        // Standard retries only, no QuotaHandler: the feeds have no allowance. The feed's absolute URL is
        // the request, so no BaseAddress.
        var rssClient = services.AddHttpClient<RssClient>();
        rssClient.AddStandardResilienceHandler();
        rssClient.AddReplyLimits(maxMegabytes: 1); // the largest saved feed is 26 KB

        // Scoped: it holds the scope's repositories.
        services.AddScoped<NewsImporter>();

        // The only news writer, so NewsImporter's load-then-insert is safe.
        services.AddHostedService<NewsPollingService>();
        return services;
    }
}
