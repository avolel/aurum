using Aurum.App.Application.Explanations;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.ServiceRegistration;

public static class ExplanationsRegistration
{
    /// <summary>The explanation pipeline, its worker and the state the health check reads.</summary>
    public static IServiceCollection AddAurumExplanations(this IServiceCollection services)
    {
        services.AddOptions<ExplanationOptions>()
            .BindConfiguration(ExplanationOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(
                o => o.PollInterval > TimeSpan.Zero,
                $"{ExplanationOptions.SectionName}:PollInterval must be set to a positive interval.")
            .ValidateOnStart();

        // Scoped, and the worker opens a new scope per row: a failed save leaves tracked rows behind.
        services.AddScoped<ExplanationPipeline>();

        // One copy: the queue lives in explanations, read by this loop only.
        services.AddHostedService<ExplanationWorker>();

        // The worker marks it when a bug stops it; the "explanations" health check reads it.
        services.AddSingleton<ExplanationWorkerState>();
        return services;
    }
}
