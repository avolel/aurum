using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aurum.Api.Hubs;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.SharedKernel.Constants;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace Aurum.Api.Tests.Modules.Auth;

/// <summary>
/// No token or password reaches <c>app_logs</c>, by any route the app has: request paths, the
/// pipeline's request rows, validation failures, the auth handler and the controllers.
/// </summary>
/// <remarks>
/// The same kind of check as the BLS key scrub: every column of every row is searched as text, so a
/// later change that starts logging a header, a query string or a request body fails here.
/// </remarks>
[Collection(PostgresCollection.Name)]
public sealed class TokenNeverLoggedTests(PostgresFixture postgres, RedisFixture redis) : IAsyncLifetime
{
    private const string Password = "Correct-Horse-7731";
    private const string WrongPassword = "Wrong-Battery-4412";
    private const string TooShortPassword = "Short-9";
    private const string NewPassword = "Brand-New-Staple-5520";

    private AurumApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        await using var db = postgres.CreateDbContext();
        await db.Users.ExecuteDeleteAsync();
        await db.AppLogs.ExecuteDeleteAsync();
        _factory = new AurumApiFactory(postgres, redis);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task A_full_session_leaves_no_token_or_password_in_any_log_row()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password })).StatusCode);

        // A refused sign-in and a validation failure, each carrying a password the logs must not hold.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/v1/sessions", new { userName = "admin", password = WrongPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/v1/users", new { userName = "bob", password = TooShortPassword })).StatusCode);

        var signedIn = await client.PostAsJsonAsync("/api/v1/sessions", new { userName = "admin", password = Password });
        var token = (await signedIn.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/price/sources")).StatusCode);

        // The hub with the token in the URL, as a browser sends it.
        await using (var hub = BrowserStyleHubConnection(token))
        {
            await hub.StartAsync();
            await hub.InvokeAsync(nameof(PriceHub.Subscribe), SupportedSymbol.Gold);
        }

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/users/me/password",
            new { currentPassword = Password, newPassword = NewPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/v1/sessions/current")).StatusCode);

        // The hub again with the now-ended token. A good hub connection writes no log row, so this is
        // what puts a row in app_logs from a request whose URL holds a token (the handler's
        // InvalidSession warning); without it, logging the query string would go unnoticed here.
        await using (var refused = BrowserStyleHubConnection(token))
        {
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => refused.StartAsync());
        }

        // Stopping the host makes the log drain write everything still queued.
        await _factory.DisposeAsync();

        await using var db = postgres.CreateDbContext();
        var rows = await db.Database.SqlQuery<string>($"SELECT app_logs::text AS \"Value\" FROM app_logs").ToListAsync();

        Assert.NotEmpty(rows);
        foreach (var secret in new[] { token, Password, WrongPassword, TooShortPassword, NewPassword })
        {
            Assert.DoesNotContain(rows, row => row.Contains(secret, StringComparison.Ordinal));
        }

        // The other half of the point: signed-in rows do say who it was.
        Assert.True(await db.AppLogs.AnyAsync(l => l.UserId != null), "No log row carries a UserId.");
    }

    private HubConnection BrowserStyleHubConnection(string token)
    {
        var server = _factory.Server;
        return new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, $"/hubs/price?access_token={Uri.EscapeDataString(token)}"), options =>
            {
                // TestServer has no socket; long polling runs over its in-memory handler.
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
            })
            .Build();
    }
}
