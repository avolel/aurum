using Testcontainers.Redis;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>The same Redis image compose runs, one per test collection.</summary>
public class RedisFixture : IAsyncLifetime
{
    private readonly RedisContainer _container = new RedisBuilder("redis:7-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
