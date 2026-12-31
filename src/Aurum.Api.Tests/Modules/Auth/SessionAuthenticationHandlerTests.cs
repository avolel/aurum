using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Aurum.Api.Auth;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Constants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Aurum.Api.Tests.Modules.Auth;

/// <summary>
/// The production registration, <c>Program.AddSessionAuthentication</c>, over a real Redis, in front of
/// probe endpoints. No Program.cs: nothing in it needs sign-in yet.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class SessionAuthenticationHandlerTests(RedisFixture redisFixture) : IAsyncLifetime
{
    private const long UserId = 42;

    private readonly ListAppLog<SessionAuthenticationHandler> _log = new();
    private ConnectionMultiplexer _redis = null!;
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private ISessionStore Sessions => _app.Services.GetRequiredService<ISessionStore>();

    public async Task InitializeAsync()
    {
        _redis = await ConnectionMultiplexer.ConnectAsync($"{redisFixture.ConnectionString},allowAdmin=true");
        await _redis.GetServers().Single().FlushDatabaseAsync();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IConnectionMultiplexer>(_redis);
        builder.Services.AddSingleton<ISessionStore, RedisSessionStore>();
        builder.Services.AddSingleton<IAppLogService<SessionAuthenticationHandler>>(_log);
        Program.AddSessionAuthentication(builder.Services);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();

        // Echoes the claims, so a test checks what an endpoint would see.
        static object Claims(ClaimsPrincipal user) => new
        {
            id = user.FindFirstValue(ClaimTypes.NameIdentifier),
            role = user.FindFirstValue(ClaimTypes.Role),
            sid = user.FindFirstValue(SessionAuthenticationHandler.SessionHashClaim),
        };
        _app.MapGet("/protected", (ClaimsPrincipal user) => Claims(user));
        _app.MapGet("/hubs/probe", (ClaimsPrincipal user) => Claims(user));
        _app.MapGet("/admin", () => "ok").RequireAuthorization(AuthConstants.AdminPolicy);
        _app.MapGet("/open", () => "ok").AllowAnonymous();
        _app.MapGet("/default-policy", () => "ok").RequireAuthorization();
        _app.MapGet("/setup", (ClaimsPrincipal user) => Claims(user)).RequireAuthorization().WithMetadata(new AllowDuringSetupAttribute());

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await _redis.DisposeAsync();
    }

    private Task<HttpResponseMessage> GetAsync(string path, string? bearer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        return _client.SendAsync(request);
    }

    [Fact]
    public async Task FallbackPolicy_NoToken_Returns401WithBearerChallenge()
    {
        var response = await GetAsync("/protected");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
    }

    [Fact]
    public async Task FallbackPolicy_ValidBearer_SignsInWithIdRoleAndHash()
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.User, setupPending: false);

        var response = await GetAsync("/protected", created.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var claims = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("42", claims.GetProperty("id").GetString());
        Assert.Equal(UserRoles.User, claims.GetProperty("role").GetString());
        // The hash, never the token: claims reach the request context and from there the logs.
        Assert.Equal(created.SessionHash, claims.GetProperty("sid").GetString());
        Assert.NotEqual(created.Token, created.SessionHash);
    }

    [Fact]
    public async Task FallbackPolicy_UnknownToken_Returns401AndLogsWithoutTheToken()
    {
        const string token = "unknown-token-value";

        var response = await GetAsync("/protected", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogType.SecurityLog, LogLevel.Warning, "InvalidSession"), (entry.LogType, entry.Level, entry.Action));
        Assert.DoesNotContain(token, entry.Details);
    }

    [Fact]
    public async Task FallbackPolicy_RevokedToken_Returns401()
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.User, setupPending: false);
        await Sessions.RevokeAllAsync(UserId);

        var response = await GetAsync("/protected", created.Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task FallbackPolicy_NonBearerScheme_Returns401()
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.User, setupPending: false);
        var request = new HttpRequestMessage(HttpMethod.Get, "/protected");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", created.Token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AccessTokenQuery_OnHubsPath_SignsIn()
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.User, setupPending: false);

        var response = await GetAsync($"/hubs/probe?access_token={created.Token}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AccessTokenQuery_OffHubsPath_Returns401()
    {
        // A token in a URL lands in proxy logs and browser history, so only the hub accepts one.
        var created = await Sessions.CreateAsync(UserId, UserRoles.User, setupPending: false);

        var response = await GetAsync($"/protected?access_token={created.Token}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AdminPolicy_UserRole_Returns403()
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.User, setupPending: false);

        var response = await GetAsync("/admin", created.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdminPolicy_AdminRole_Returns200()
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.Admin, setupPending: false);

        var response = await GetAsync("/admin", created.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/protected")]        // the fallback policy
    [InlineData("/default-policy")]   // what a plain [Authorize] uses
    [InlineData("/admin")]
    public async Task EveryPolicy_SetupPending_Returns403(string path)
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.Admin, setupPending: true);

        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(path, created.Token)).StatusCode);

        await Sessions.FinishSetupAsync(created.SessionHash);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(path, created.Token)).StatusCode);
    }

    [Fact]
    public async Task AllowDuringSetup_SetupPending_IsServedWithNoRoleClaim()
    {
        var created = await Sessions.CreateAsync(UserId, UserRoles.Admin, setupPending: true);

        var response = await GetAsync("/setup", created.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var claims = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("42", claims.GetProperty("id").GetString());
        // POST /users trusts the role claim alone, so a pending Admin must not carry one.
        Assert.Equal(JsonValueKind.Null, claims.GetProperty("role").ValueKind);
    }

    [Fact]
    public async Task AllowDuringSetup_NoToken_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/setup")).StatusCode);
    }

    [Fact]
    public async Task AllowAnonymous_NoToken_Returns200()
    {
        var response = await GetAsync("/open");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
