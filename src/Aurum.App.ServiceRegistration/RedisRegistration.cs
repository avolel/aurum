using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Aurum.App.ServiceRegistration;

public static class RedisRegistration
{
    public static IServiceCollection AddAurumRedis(this IServiceCollection services, string redisConnectionString)
    {
        // One multiplexer for the process: it is thread-safe and meant to be shared. Connected on first
        // use; abortConnect=false makes a Redis that is down at that moment fail the call that needs it,
        // not the app, and the client keeps reconnecting in the background.
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(redisConnectionString);
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });
        return services;
    }
}
