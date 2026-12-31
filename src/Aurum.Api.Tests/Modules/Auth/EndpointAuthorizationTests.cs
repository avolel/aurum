using System.Net;
using Aurum.Api.Auth;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.SharedKernel.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.Api.Tests.Modules.Auth;

/// <summary>Which endpoints of the real Program.cs are open, and that the rest refuse a caller with no token.</summary>
[Collection(PostgresCollection.Name)]
public sealed class EndpointAuthorizationTests(PostgresFixture postgres, RedisFixture redis) : IAsyncLifetime
{
    private readonly AurumApiFactory _factory = new(postgres, redis);

    public static TheoryData<string, string> ProtectedEndpoints => new()
    {
        { "GET", "/api/v1/price/live" },
        { "GET", "/api/v1/price/history" },
        { "GET", "/api/v1/price/sources" },
        { "GET", "/api/v1/events" },
        { "GET", "/api/v1/explanations" },
        { "GET", "/api/v1/explanations/9" },
        { "GET", "/api/v1/macro/snapshot" },
        { "GET", "/api/v1/users/me" },
        { "PUT", "/api/v1/users/me/password" },
        { "PUT", "/api/v1/users/me/profile" },
        { "PUT", "/api/v1/users/me/setup" },
        { "PUT", "/api/v1/users/9/password" },
        { "PUT", "/api/v1/users/9/status" },
        { "DELETE", "/api/v1/sessions/current" },
        { "DELETE", "/api/v1/sessions" },
        { "POST", "/hubs/price/negotiate?negotiateVersion=1" },
    };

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
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task Protected_endpoint_without_a_token_returns_401(string method, string path)
    {
        var response = await _factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public void Endpoints_allowed_during_setup_are_exactly_me_setup_and_sign_out()
    {
        // Every other signed-in endpoint refuses a user who hasn't finished setup. A new
        // [AllowDuringSetup] fails here and has to be added on purpose.
        var allowed = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<AllowDuringSetupAttribute>() is not null)
            .Select(e => $"{e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()!.HttpMethods.Single()} /{e.RoutePattern.RawText!.TrimStart('/')}")
            .Order()
            .ToList();

        Assert.Equal(["DELETE /api/v1/sessions/current", "GET /api/v1/users/me", "PUT /api/v1/users/me/setup"], allowed);
    }

    [Fact]
    public async Task Protected_endpoints_during_setup_return_403_except_the_marked_ones()
    {
        // An Admin session, so no 403 here can come from the role alone being too low.
        var client = await _factory.CreateSignedInClientAsync(UserRoles.Admin, setupPending: true);
        var served = new List<string>();

        // Sign-out goes last, because it ends the session the other calls use.
        foreach (var (method, path) in ProtectedEndpoints
                     .Select(row => ((string)row[0], (string)row[1]))
                     .OrderBy(e => e == ("DELETE", "/api/v1/sessions/current")))
        {
            var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));
            Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
            if (response.StatusCode != HttpStatusCode.Forbidden)
            {
                served.Add($"{method} {path}");
            }
        }

        Assert.Equal(["GET /api/v1/users/me", "PUT /api/v1/users/me/setup", "DELETE /api/v1/sessions/current"], served);
    }

    [Fact]
    public async Task Price_endpoint_with_a_token_is_served()
    {
        var client = await _factory.CreateSignedInClientAsync();

        // 503 is "no price held yet": past sign-in, which is the point.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/v1/price/live")).StatusCode);
    }
}
