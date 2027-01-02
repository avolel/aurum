using System.Net;
using Aurum.App.Logging;
using Aurum.App.Infrastructure.Pricing;
using Aurum.App.Infrastructure.Pricing.Cache;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Jobs;
using Aurum.App.Infrastructure.Pricing.Quota;
using Aurum.App.Infrastructure.Pricing.Sources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Timeout;

namespace Aurum.App.ServiceRegistration;

public static class PricingRegistration
{
    /// <summary>
    /// The pricing options and their validators, the singletons that outlive a poll, the feed, the
    /// three price sources and the poller.
    /// </summary>
    public static IServiceCollection AddAurumPricing(this IServiceCollection services)
    {
        // ── Pricing options ───────────────────────────────────────────────────────────────────────

        services.AddOptions<PriceSourcesOptions>()
            // Bound onto the dictionary so the section's children are the map's entries (D-9).
            .Configure<IConfiguration>((options, cfg) =>
                cfg.GetSection(PriceSourcesOptions.SectionName).Bind(options.Sources))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<PricePollingOptions>()
            .BindConfiguration(PricePollingOptions.SectionName)
            .Validate(
                o => TimerInterval.IsValid(o.PollInterval),
                $"{PricePollingOptions.SectionName}:PollInterval {TimerInterval.Rule}")
            .Validate(
                PricePollingOptions.StaleAfterExceedsPollInterval,
                $"{PricePollingOptions.SectionName}:StaleAfter must be unset or longer than PollInterval; "
                  + "at or below it, every price is flagged stale one poll after it arrives.")
            .ValidateOnStart();

        // Reads PollInterval rather than duplicating it: the buffer must cover 1d at the real cadence (D-17).
        services.AddOptions<DeltaEngineOptions>()
            .BindConfiguration(DeltaEngineOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate<IOptions<PricePollingOptions>>(
                (o, polling) => DeltaEngineOptions.BufferCoversLongestWindow(o, polling.Value.PollInterval),
                $"{DeltaEngineOptions.SectionName}:MaxSamplesPerSymbol must hold one day plus the 1d window's "
                  + "tolerance at PricePolling:PollInterval; below that the 1d window never has a starting price.")
            .ValidateOnStart();

        services.AddOptions<SignificanceOptions>()
            .BindConfiguration(SignificanceOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(
                SignificanceOptions.WindowKeysAreKnown,
                $"{SignificanceOptions.SectionName}:Windows has a key that is not a window code "
                  + $"({string.Join(", ", DeltaWindow.All.Select(w => w.Code))}); a typo switches that window off.")
            .Validate(
                SignificanceOptions.ValuesAreInRange,
                $"{SignificanceOptions.SectionName}: every MinPercent and Cooldown must be positive, and "
                  + "CrossSourceMagnitudeMultiplier must be at least 1.")
            .Validate(
                SignificanceOptions.MoveLimitsAreInRange,
                $"{SignificanceOptions.SectionName}: MoveJoinGap must be positive, and MoveMaxLength at least "
                  + "MoveJoinGap; at zero, nearly every event starts its own move.")
            // Reads PollInterval rather than duplicating it: the gap must cover one poll at the real cadence (D-32).
            .Validate<IOptions<PricePollingOptions>>(
                (o, polling) => SignificanceOptions.JoinGapCoversPollInterval(o, polling.Value.PollInterval),
                $"{SignificanceOptions.SectionName}:MoveJoinGap must be at least PricePolling:PollInterval; "
                  + "below it, every poll starts a new move.")
            .ValidateOnStart();

        services.AddOptions<PriceFeedResilienceOptions>()
            .BindConfiguration(PriceFeedResilienceOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<PriceFeedCircuitOptions>()
            .BindConfiguration(PriceFeedCircuitOptions.SectionName)
            .ValidateOnStart();

        // ValidateDataAnnotations() does not descend into the source map; this validator does (D-9).
        services.AddSingleton<IValidateOptions<PriceSourcesOptions>, PriceSourcesOptionsValidator>();
        services.AddSingleton<IValidateOptions<PriceFeedCircuitOptions>, PriceFeedCircuitOptionsValidator>();

        // ── Pricing services ──────────────────────────────────────────────────────────────────────

        // Singletons: each holds state that must outlive a poll, and none holds an HttpClient (D-12).
        // The cache and the delta engine reach the database through IServiceScopeFactory (D-16, D-17).
        // A factory because the constructor is internal, and the container only calls public ones (D-20).
        services.AddSingleton(sp => new SourceCircuitStore(
            sp.GetServices<RegisteredPriceSource>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<IOptions<PriceFeedCircuitOptions>>()));
        services.AddSingleton<ILatestQuoteCache, LatestQuoteCache>();
        services.AddSingleton<IDeltaEngine, DeltaEngine>();

        services.AddScoped<IQuotaGovernor, PostgresQuotaGovernor>();

        // Scoped: it holds typed clients, whose handlers the factory recycles (D-12).
        services.AddScoped<IPriceFeed, FailoverPriceFeed>();

        // Each source's typed client, its resilience pipeline and its QuotaHandler.
        AddPriceSource<GoldApiIoSource>(services, GoldApiIoSource.SourceCode, (b, getOptions) =>
            b.ConfigureHttpClient((sp, http) =>
                http.DefaultRequestHeaders.Add("x-access-token", getOptions(sp).ApiKey)));

        AddPriceSource<ApiNinjasSource>(services, ApiNinjasSource.SourceCode, (b, getOptions) =>
            b.ConfigureHttpClient((sp, http) =>
                http.DefaultRequestHeaders.Add("X-Api-Key", getOptions(sp).ApiKey)));

        AddPriceSource<MetalPriceApiSource>(services, MetalPriceApiSource.SourceCode, (b, getOptions) =>
            b.AddHttpMessageHandler(sp => new QueryKeyAuthHandler(getOptions(sp).ApiKey)));

        services.AddHostedService<PricePollingService>();
        return services;
    }

    /// <summary>
    /// Registers a source's typed client with its resilience pipeline and QuotaHandler, then exposes
    /// it as <see cref="IPriceSource"/>. Auth is the only per-provider part (D-12).
    /// </summary>
    internal static void AddPriceSource<T>(
        IServiceCollection services,
        string sourceCode,
        Action<IHttpClientBuilder, Func<IServiceProvider, PriceSourceOptions>> configureAuth)
        where T : class, IPriceSource
    {
        PriceSourceOptions GetOptions(IServiceProvider sp) =>
            sp.GetRequiredService<IOptions<PriceSourcesOptions>>().Value.RequireByCode(sourceCode);

        var clientBuilder = services.AddHttpClient<T>((sp, http) =>
        {
            var options = GetOptions(sp);
            http.BaseAddress = options.BaseUrl;
            // Only ends a stalled body, which is read after the pipeline. Must stay longer than
            // TotalTimeout, so every other timeout comes from inside, where retry can see it (D-13).
            http.Timeout = options.TotalTimeout + ReplyLimits.BodyMargin;
            http.MaxResponseContentBufferSize = 64 * 1024; // a quote is under 1 KB
        });

        // Must stay above QuotaHandler so every retry attempt is charged its own lease (D-7, D-13).
        // Not chained: AddResilienceHandler does not return IHttpClientBuilder.
        clientBuilder.AddResilienceHandler("price-source", (pipeline, context) =>
        {
            var options = GetOptions(context.ServiceProvider);

            var resilience = context.ServiceProvider
                .GetRequiredService<IOptions<PriceFeedResilienceOptions>>().Value;

            // Outermost: caps the whole retry sequence.
            pipeline.AddTimeout(options.TotalTimeout);

            // Polly refuses zero retries (D-30), so one attempt means no retry step.
            if (resilience.MaxAttempts > 1)
            {
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    // PriceSourceException is thrown above this pipeline, so it can never be seen here
                    // (D-14). QuotaExhaustedException is a failover signal, not a retry signal.
                    ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                        .Handle<TimeoutRejectedException>()
                        .Handle<HttpRequestException>()

                        // A failing status is a result, not an exception; without this a 503 is never
                        // retried. 402 arrives as QuotaExhaustedException via QuotaHandler, and so does 429
                        // where it ends the month. Any other 429 is not retried either (D-48).
                        .HandleResult(response =>
                            response.StatusCode is HttpStatusCode.RequestTimeout
                                                or >= HttpStatusCode.InternalServerError),
                    // Polly counts retries, the setting counts attempts. Convert here and nowhere else (D-15).
                    MaxRetryAttempts = resilience.MaxAttempts - 1,
                    BackoffType = DelayBackoffType.Exponential,
                    Delay = resilience.RetryBackoffBase,

                    // Must stay false: this options type defaults it to true, and jitter breaks the
                    // schedule MinimumTotalTimeout models (D-15).
                    UseJitter = false,
                });
            }

            // Innermost: a fresh budget per attempt. A timed-out attempt has still spent its lease (D-7).
            pipeline.AddTimeout(options.RequestTimeout);
        });

        clientBuilder.AddHttpMessageHandler(sp => new QuotaHandler(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sourceCode,
            GetOptions(sp).TooManyRequestsEndsMonth,
            sp.GetRequiredService<IAppLogService<QuotaHandler>>()));

        configureAuth(clientBuilder, GetOptions);

        // Transient, matching the typed client's own lifetime.
        services.AddTransient<IPriceSource>(sp => sp.GetRequiredService<T>());
        services.AddSingleton(new RegisteredPriceSource(sourceCode));
    }
}
