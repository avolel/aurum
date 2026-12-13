using Aurum.App.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.ServiceRegistration;

public static class AppLoggingRegistration
{
    /// <summary>
    /// The queue, <see cref="IAppLogService{T}"/> and the drain that writes to <c>app_logs</c>.
    /// <see cref="IRequestContextAccessor"/> is registered in Program.cs: its implementation reads
    /// the HTTP context and lives in Aurum.Api (D-39).
    /// </summary>
    public static IServiceCollection AddAurumAppLogging(this IServiceCollection services)
    {
        // Singleton because it owns the channel; a scoped queue would drop its rows when the scope ends.
        services.AddSingleton<IAppLogQueue, AppLogQueue>();
        services.AddSingleton(typeof(IAppLogService<>), typeof(AppLogService<>));
        services.AddHostedService<AppLogDrainService>();
        return services;
    }
}
