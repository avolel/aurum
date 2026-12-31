using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.SharedKernel.Constants;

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

    // Register is open only while the table is empty.
    public Task InitializeAsync() => postgres.ClearAsync("users");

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

    private async Task<string> SignInAsync(string userName)
    {
        var signedIn = await _factory.CreateClient()
            .PostAsJsonAsync("/api/v1/sessions", new { userName, password = Password });
        Assert.Equal(HttpStatusCode.Created, signedIn.StatusCode);
        return (await DataAsync(signedIn)).GetProperty("token").GetString()!;
    }

    private HttpClient ClientFor(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task FinishSetupAsync(HttpClient client) =>
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/users/me/setup",
            new { newPassword = "a password of my own", profile = new { firstName = "Alice", lastName = "Smith" } })).StatusCode);

    [Fact]
    public async Task SetupPendingAdmin_CannotCreateUsersUntilSetupIsDoneThenTheSameTokenCan()
    {
        // POST /users skips the access rules, so only the missing role claim stops this one.
        await _factory.CreateClient().PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });
        await ClientFor(await SignInAsync("admin")).PostAsJsonAsync("/api/v1/users",
            new { userName = "admin2", password = Password, role = UserRoles.Admin });
        var newAdmin = ClientFor(await SignInAsync("admin2"));

        Task<HttpResponseMessage> CreateUserAsync() =>
            newAdmin.PostAsJsonAsync("/api/v1/users", new { userName = "mallory", password = Password });

        Assert.Equal(HttpStatusCode.Forbidden, (await CreateUserAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await newAdmin.GetAsync("/api/v1/price/sources")).StatusCode);

        await FinishSetupAsync(newAdmin);

        Assert.Equal(HttpStatusCode.Created, (await CreateUserAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await newAdmin.GetAsync("/api/v1/price/sources")).StatusCode);
    }

    [Fact]
    public async Task SignOutEveryone_ByAnAdmin_KeepsOnlyTheCallingSession()
    {
        await _factory.CreateClient().PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });
        var caller = ClientFor(await SignInAsync("admin"));
        Assert.Equal(HttpStatusCode.Created, (await caller.PostAsJsonAsync("/api/v1/users",
            new { userName = "admin2", password = Password, role = UserRoles.Admin })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await caller.PostAsJsonAsync("/api/v1/users",
            new { userName = "alice", password = Password })).StatusCode);
        var callersOtherDevice = ClientFor(await SignInAsync("admin"));
        var secondAdmin = ClientFor(await SignInAsync("admin2"));
        var user = ClientFor(await SignInAsync("alice"));

        Assert.Equal(HttpStatusCode.OK, (await caller.DeleteAsync("/api/v1/sessions")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await caller.GetAsync("/api/v1/users/me")).StatusCode);
        foreach (var signedOut in new[] { callersOtherDevice, secondAdmin, user })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await signedOut.GetAsync("/api/v1/users/me")).StatusCode);
        }
    }

    [Fact]
    public async Task SaveOwnProfile_SignedIn_IsReturnedByMeAndTheUserList()
    {
        await _factory.CreateClient().PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });
        var client = ClientFor(await SignInAsync("admin"));
        Assert.Equal(JsonValueKind.Null, (await DataAsync(await client.GetAsync("/api/v1/users/me"))).GetProperty("profile").ValueKind);

        var saved = await client.PutAsJsonAsync("/api/v1/users/me/profile", new { firstName = "Alice", lastName = "Smith" });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var me = await DataAsync(await client.GetAsync("/api/v1/users/me"));
        var listed = Assert.Single((await DataAsync(await client.GetAsync("/api/v1/users"))).EnumerateArray());
        Assert.All([me, listed], user => Assert.Equal("Smith", user.GetProperty("profile").GetProperty("lastName").GetString()));
        Assert.False(me.GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task CompleteSetup_NewUser_ReplacesTheTemporaryPasswordAndSavesTheProfileOnce()
    {
        const string ownPassword = "a password of my own";
        await _factory.CreateClient().PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });
        await ClientFor(await SignInAsync("admin")).PostAsJsonAsync("/api/v1/users", new { userName = "alice", password = Password });
        var alice = ClientFor(await SignInAsync("alice"));
        var otherDevice = ClientFor(await SignInAsync("alice"));
        Assert.True((await DataAsync(await alice.GetAsync("/api/v1/users/me"))).GetProperty("mustChangePassword").GetBoolean());

        Task<HttpResponseMessage> SetUpAsync(string newPassword) => alice.PutAsJsonAsync("/api/v1/users/me/setup",
            new { newPassword, profile = new { firstName = "Alice", lastName = "Smith" } });

        Assert.Equal(HttpStatusCode.BadRequest,
            (await alice.PutAsJsonAsync("/api/v1/users/me/setup", new { newPassword = ownPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetUpAsync(Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetUpAsync(ownPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SetUpAsync("yet another password")).StatusCode);

        var me = await DataAsync(await alice.GetAsync("/api/v1/users/me"));
        Assert.False(me.GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal("Alice", me.GetProperty("profile").GetProperty("firstName").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await otherDevice.GetAsync("/api/v1/users/me")).StatusCode);

        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/v1/sessions", new { userName = "alice", password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/v1/sessions", new { userName = "alice", password = ownPassword })).StatusCode);
    }

    [Fact]
    public async Task SignOutEveryone_ByAUser_Returns403()
    {
        await _factory.CreateClient().PostAsJsonAsync("/api/v1/users", new { userName = "admin", password = Password });
        await ClientFor(await SignInAsync("admin"))
            .PostAsJsonAsync("/api/v1/users", new { userName = "alice", password = Password });
        var user = ClientFor(await SignInAsync("alice"));
        // Otherwise the 403 below would come from the unfinished setup, not from the role.
        await FinishSetupAsync(user);

        Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync("/api/v1/sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/v1/users/me")).StatusCode);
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
