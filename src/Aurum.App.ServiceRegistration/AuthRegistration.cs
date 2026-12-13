using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.App.ServiceRegistration;

public static class AuthRegistration
{
    /// <summary>
    /// The password service and the session store. The <c>Session</c> scheme and its policies
    /// stay in <c>Program.AddSessionAuthentication</c>: the handler lives in Aurum.Api (D-39).
    /// </summary>
    public static IServiceCollection AddAurumAuthServices(this IServiceCollection services)
    {
        // Singletons: neither holds request state, and the store shares the one multiplexer.
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<ISessionStore, RedisSessionStore>();
        return services;
    }
}
