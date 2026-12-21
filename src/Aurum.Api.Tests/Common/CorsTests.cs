using Aurum.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace Aurum.Api.Tests.Common;

/// <summary>
/// Only the Expo dev server may call from another address, and only in Development (D-41). In
/// production the web container serves the browser from the API's own address.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class CorsTests(PostgresFixture postgres, RedisFixture redis) : IAsyncLifetime
{
    private const string ExpoDevServer = "http://localhost:8081";

    private readonly AurumApiFactory _factory = new(postgres, redis);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Development_allows_the_Expo_dev_server_before_sign_in()
    {
        using var factory = _factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));

        // A preflight carries no token, so this also checks CORS runs before authentication.
        var response = await factory.CreateClient().SendAsync(Preflight(ExpoDevServer));

        Assert.Equal([ExpoDevServer], response.Headers.GetValues("Access-Control-Allow-Origin"));
        Assert.Equal(["true"], response.Headers.GetValues("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task Development_refuses_any_other_address()
    {
        using var factory = _factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));

        var response = await factory.CreateClient().SendAsync(Preflight("http://localhost:3000"));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Production_sends_no_CORS_header_even_to_the_Expo_dev_server()
    {
        using var factory = _factory.WithWebHostBuilder(b => b.UseEnvironment("Production"));

        var response = await factory.CreateClient().SendAsync(Preflight(ExpoDevServer));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/price/live");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");
        return request;
    }
}
