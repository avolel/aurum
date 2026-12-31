using System.Net;
using Aurum.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.Api.Tests.Modules.Auth;

/// <summary>Which endpoints of the real Program.cs are open, and that the rest refuse a caller with no token.</summary>
[Collection(PostgresCollection.Name)]
public sealed class EndpointAuthorizationTests(PostgresFixture postgres, RedisFixture redis) : IAsyncLifetime
{
    private readonly AurumApiFactory _factory = new(postgres, redis);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public void Open_endpoints_are_exactly_sign_in_register_health_and_the_OpenAPI_document()
    {
        // The fallback policy closes everything else, so this list is the whole open surface. A new
        // [AllowAnonymous] anywhere fails here and has to be added on purpose.
        var open = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => $"{string.Join(",", e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? ["*"])} /{e.RoutePattern.RawText!.TrimStart('/')}")
            .Order()
            .ToList();

        Assert.Equal(
            [
                "* /health",
                "* /health/ready",
                "GET /openapi/{documentName}.json",
                "POST /api/v1/sessions",
                "POST /api/v1/users",
            ],
            open);
    }

    [Theory]
    [InlineData("GET", "/api/v1/price/live")]
    [InlineData("GET", "/api/v1/price/history")]
    [InlineData("GET", "/api/v1/price/sources")]
    [InlineData("GET", "/api/v1/events")]
    [InlineData("GET", "/api/v1/explanations")]
    [InlineData("GET", "/api/v1/explanations/9")]
    [InlineData("GET", "/api/v1/macro/snapshot")]
    [InlineData("GET", "/api/v1/users/me")]
    [InlineData("PUT", "/api/v1/users/me/password")]
    [InlineData("PUT", "/api/v1/users/me/profile")]
    [InlineData("PUT", "/api/v1/users/me/setup")]
    [InlineData("PUT", "/api/v1/users/9/password")]
    [InlineData("PUT", "/api/v1/users/9/status")]
    [InlineData("DELETE", "/api/v1/sessions/current")]
    [InlineData("DELETE", "/api/v1/sessions")]
    [InlineData("POST", "/hubs/price/negotiate?negotiateVersion=1")]
    public async Task Protected_endpoint_without_a_token_returns_401(string method, string path)
    {
        var response = await _factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Price_endpoint_with_a_token_is_served()
    {
        var client = await _factory.CreateSignedInClientAsync();

        // 503 is "no price held yet": past sign-in, which is the point.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/v1/price/live")).StatusCode);
    }
}
