using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.Api.Tests.Modules.Auth;

/// <summary>
/// The sign-in round trip through the real Program.cs: routes, JSON binding, the Session scheme,
/// claims into the commands, and Postgres and Redis behind them.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class AuthEndpointsTests(PostgresFixture postgres, RedisFixture redis) : IAsyncLifetime
{
    private const string Password = "a long enough password";

    private readonly AurumApiFactory _factory = new(postgres, redis);

    public async Task InitializeAsync()
    {
        // Register is open only while the table is empty.
        await using var db = postgres.CreateDbContext();
        await db.Users.ExecuteDeleteAsync();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");

    [Fact]
    public async Task FirstUser_RegistersSignsInReadsMeAndSignsOut()
    {
        var client = _factory.CreateClient();

        var registered = await client.PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        Assert.Equal(UserRoles.Admin, (await DataAsync(registered)).GetProperty("role").GetString());

        var signedIn = await client.PostAsJsonAsync("/api/v1/sessions", new { userName = "ADMIN", password = Password });
        Assert.Equal(HttpStatusCode.Created, signedIn.StatusCode);
        var token = (await DataAsync(signedIn)).GetProperty("token").GetString();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/users/me")).StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var me = await client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal("admin", (await DataAsync(me)).GetProperty("userName").GetString());

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/v1/sessions/current")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/users/me")).StatusCode);
    }

    [Fact]
    public async Task SecondAnonymousRegister_Returns401()
    {
        var client = _factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });

        var second = await client.PostAsJsonAsync("/api/v1/users", new { userName = "mallory", password = Password });

        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
    }

    [Fact]
    public async Task WrongPassword_Returns401WithTheSameMessageAsAnUnknownName()
    {
        var client = _factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });

        var wrong = await client.PostAsJsonAsync("/api/v1/sessions", new { userName = "admin", password = "not it at all" });
        var unknown = await client.PostAsJsonAsync("/api/v1/sessions", new { userName = "nobody", password = Password });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(await wrong.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
    }
}
