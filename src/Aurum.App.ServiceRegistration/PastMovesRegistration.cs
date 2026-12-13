using Aurum.App.Application.PastMoves;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.ServiceRegistration;

public static class PastMovesRegistration
{
    /// <summary>The past-move seeder and the startup service that runs it.</summary>
    public static IServiceCollection AddAurumPastMoves(this IServiceCollection services)
    {
        services.AddOptions<PastMovesOptions>()
            .BindConfiguration(PastMovesOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Scoped: it holds the scope's repositories.
        services.AddScoped<PastMoveSeeder>();

        // Once at startup. In this process so the Ollama lock covers it (D-33).
        services.AddHostedService<PastMoveSeedService>();
        return services;
    }
}
