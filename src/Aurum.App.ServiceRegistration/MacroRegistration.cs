using Aurum.App.Infrastructure.Pricing;
using Aurum.App.Infrastructure.Pricing.Jobs;
using Aurum.App.Infrastructure.Pricing.Macro;
using Aurum.App.Infrastructure.Pricing.Sources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Aurum.App.ServiceRegistration;

public static class MacroRegistration
{
    /// <summary>FRED and BLS: their settings, clients, the importer and the poller.</summary>
    public static IServiceCollection AddAurumMacro(this IServiceCollection services)
    {
        // A blank key fails boot rather than every request (D-9, D-22).
        services.AddOptions<FredOptions>()
            .BindConfiguration(FredOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<MacroPollingOptions>()
            .BindConfiguration(MacroPollingOptions.SectionName)
            .Validate(
                o => o.RefreshInterval > TimeSpan.Zero,
                $"{MacroPollingOptions.SectionName}:RefreshInterval must be set to a positive interval.")
            .Validate<TimeProvider>(
                (o, clock) => o.HistoryStart < DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime),
                $"{MacroPollingOptions.SectionName}:HistoryStart must be set to a past date.")
            .ValidateOnStart();

        // Standard retries only, no QuotaHandler: FRED limits per minute, not per month (D-22).
        var fredClient = services.AddHttpClient<FredClient>((sp, http) =>
            http.BaseAddress = sp.GetRequiredService<IOptions<FredOptions>>().Value.BaseUrl);

        // Not chained: AddStandardResilienceHandler does not return IHttpClientBuilder.
        fredClient.AddStandardResilienceHandler();
        fredClient.AddReplyLimits(maxMegabytes: 5); // a daily series since 2006 is about 0.5 MB
        fredClient.AddHttpMessageHandler(sp =>
            new QueryKeyAuthHandler(sp.GetRequiredService<IOptions<FredOptions>>().Value.ApiKey));

        // Release-morning figures (D-23). The key goes in the POST body, so no auth handler. No QuotaHandler:
        // BLS limits per day, and a retried 429 costs at most 3 of the 500.
        services.AddOptions<BlsOptions>()
            .BindConfiguration(BlsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var blsClient = services.AddHttpClient<BlsClient>((sp, http) =>
            http.BaseAddress = sp.GetRequiredService<IOptions<BlsOptions>>().Value.BaseUrl);
        blsClient.AddStandardResilienceHandler();
        blsClient.AddReplyLimits(maxMegabytes: 1); // a year of all four series is 4 KB

        // Scoped: it holds the scope's repositories.
        services.AddScoped<FredImporter>();

        // The only macro writer (D-23).
        services.AddHostedService<MacroPollingService>();
        return services;
    }
}
