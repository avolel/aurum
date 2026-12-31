using Aurum.App.Infrastructure.AI.Ollama;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Aurum.App.ServiceRegistration;

public static class OllamaRegistration
{
    /// <summary>
    /// The Ollama settings, the named client and its resilience handler, and the singleton client.
    /// A method so the lock and retry tests drive this pipeline, not a copy of it.
    /// </summary>
    public static IServiceCollection AddAurumOllama(this IServiceCollection services)
    {
        services.AddOptions<OllamaOptions>()
            .BindConfiguration(OllamaOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // ValidateDataAnnotations() does not descend into the job map; this validator does.
        services.AddSingleton<IValidateOptions<OllamaOptions>, OllamaOptionsValidator>();

        // Named, not typed: the container makes a new typed client each time, and each would get its own lock.
        var ollamaClient = services.AddHttpClient(OllamaOptions.HttpClientName, (sp, http) =>
            http.BaseAddress = sp.GetRequiredService<IOptions<OllamaOptions>>().Value.BaseUrl);

        ollamaClient.AddStandardResilienceHandler()
            .Configure((resilience, sp) =>
            {
                var ollama = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;

                resilience.AttemptTimeout.Timeout = ollama.RequestTimeout;
                resilience.TotalRequestTimeout.Timeout = ollama.TotalTimeout;

                // Polly counts retries, the setting counts attempts.
                resilience.Retry.MaxRetryAttempts = ollama.MaxAttempts - 1;
                // Fixed and without jitter, so TotalTimeout's sum matches the real schedule.
                resilience.Retry.BackoffType = DelayBackoffType.Constant;
                resilience.Retry.Delay = OllamaOptions.RetryDelay;
                resilience.Retry.UseJitter = false;

                // The handler refuses to start if this is under twice the attempt timeout.
                resilience.CircuitBreaker.SamplingDuration = ollama.RequestTimeout * 2;
            });

        // Ends a stalled body, which is read after the pipeline and with the client's lock held (D-13).
        // After AddStandardResilienceHandler, which switches the timeout off.
        ollamaClient.ConfigureHttpClient((sp, http) =>
            http.Timeout = sp.GetRequiredService<IOptions<OllamaOptions>>().Value.TotalTimeout + ReplyLimits.BodyMargin);

        // Singleton: the lock inside it must be the only one in the process.
        services.AddSingleton<IOllamaClient, OllamaClient>();

        // Logs and never throws, so a missing model or a stopped Ollama can't stop the price feed.
        services.AddHostedService<OllamaStartupCheck>();
        return services;
    }
}
