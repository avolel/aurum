using System.Buffers.Text;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.Time.Testing;
using StackExchange.Redis;

namespace Aurum.Api.Tests.Modules.Auth;

/// <remarks>The collection's Redis, emptied before each test.</remarks>
[Collection(PostgresCollection.Name)]
public sealed class RedisSessionStoreTests(RedisFixture redisFixture) : IAsyncLifetime
{
    private const long Alice = 1;
    private const long Bob = 2;

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
    private ConnectionMultiplexer _redis = null!;
    private RedisSessionStore _store = null!;

    private IDatabase Db => _redis.GetDatabase();

    public async Task InitializeAsync()
    {
        // allowAdmin: FLUSHDB is an admin command.
        _redis = await ConnectionMultiplexer.ConnectAsync($"{redisFixture.ConnectionString},allowAdmin=true");
        await _redis.GetServers().Single().FlushDatabaseAsync();
        _store = new RedisSessionStore(_redis, _clock);
    }

    public async Task DisposeAsync() => await _redis.DisposeAsync();

    [Fact]
    public async Task GetAndSlideAsync_NewSession_ReturnsUserRoleAndHash()
    {
        var created = await _store.CreateAsync(Alice, UserRoles.Admin, setupPending: false);

        var session = await _store.GetAndSlideAsync(created.Token);

        Assert.Equal(new ActiveSession(Alice, UserRoles.Admin, created.SessionHash, SetupPending: false), session);
    }

    [Fact]
    public async Task CreateAsync_Token_Is32RandomBytesInBase64Url()
    {
        var first = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var second = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);

        Assert.Equal(32, Base64Url.DecodeFromChars(first.Token).Length);
        Assert.NotEqual(first.Token, second.Token);
    }

    [Fact]
    public async Task CreateAsync_AnySession_RedisHoldsTheHashNeverTheToken()
    {
        var created = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);

        Assert.Equal(RedisSessionStore.HashToken(created.Token), created.SessionHash);
        Assert.True(await Db.KeyExistsAsync(RedisSessionStore.SessionKey(created.SessionHash)));

        // Every key and every value, so a dump of this Redis can't hand out the token.
        foreach (var key in _redis.GetServers().Single().Keys())
        {
            Assert.DoesNotContain(created.Token, key.ToString());
            var value = await Db.KeyTypeAsync(key) == RedisType.Set
                ? string.Join(",", await Db.SetMembersAsync(key))
                : (await Db.StringGetAsync(key)).ToString();
            Assert.DoesNotContain(created.Token, value);
        }
    }

    [Fact]
    public async Task CreateAsync_AnySession_ExpiresAtIsClockPlusIdleTimeout()
    {
        var created = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);

        Assert.Equal(_clock.GetUtcNow() + AuthConstants.SessionIdleTimeout, created.ExpiresAt);
    }

    [Fact]
    public async Task CreateAsync_AnySession_SessionKeyExpiresButUserSetDoesNot()
    {
        var created = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);

        var ttl = await Db.KeyTimeToLiveAsync(RedisSessionStore.SessionKey(created.SessionHash));
        Assert.InRange(ttl!.Value, AuthConstants.SessionIdleTimeout - TimeSpan.FromMinutes(1), AuthConstants.SessionIdleTimeout);

        // If the set expired first, RevokeAllAsync would miss a live session.
        Assert.Null(await Db.KeyTimeToLiveAsync(RedisSessionStore.UserSessionsKey(Alice)));
    }

    [Fact]
    public async Task GetAndSlideAsync_UnknownToken_ReturnsNull()
    {
        Assert.Null(await _store.GetAndSlideAsync("not-a-token"));
    }

    [Fact]
    public async Task GetAndSlideAsync_SessionNearExpiry_RestartsIdleTimer()
    {
        var created = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var key = RedisSessionStore.SessionKey(created.SessionHash);
        await Db.KeyExpireAsync(key, TimeSpan.FromMinutes(1));

        await _store.GetAndSlideAsync(created.Token);

        var ttl = await Db.KeyTimeToLiveAsync(key);
        Assert.InRange(ttl!.Value, AuthConstants.SessionIdleTimeout - TimeSpan.FromMinutes(1), AuthConstants.SessionIdleTimeout);
    }

    [Fact]
    public async Task FinishSetupAsync_PendingSession_ClearsTheMarkAndKeepsTheTokenRoleAndExpiry()
    {
        var created = await _store.CreateAsync(Alice, UserRoles.Admin, setupPending: true);
        Assert.True((await _store.GetAndSlideAsync(created.Token))!.SetupPending);
        var key = RedisSessionStore.SessionKey(created.SessionHash);
        await Db.KeyExpireAsync(key, TimeSpan.FromMinutes(5));

        await _store.FinishSetupAsync(created.SessionHash);

        Assert.InRange((await Db.KeyTimeToLiveAsync(key))!.Value, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(5));
        Assert.Equal(new ActiveSession(Alice, UserRoles.Admin, created.SessionHash, SetupPending: false),
            await _store.GetAndSlideAsync(created.Token));
    }

    [Fact]
    public async Task FinishSetupAsync_EndedSession_IsNotBroughtBack()
    {
        var created = await _store.CreateAsync(Alice, UserRoles.User, setupPending: true);
        await _store.RevokeAsync(Alice, created.SessionHash);

        await _store.FinishSetupAsync(created.SessionHash);

        Assert.Null(await _store.GetAndSlideAsync(created.Token));
    }

    [Fact]
    public async Task GetAndSlideAsync_SessionStoredBeforeTheMarkExisted_CountsAsFinished()
    {
        const string token = "from-an-older-version";
        await Db.StringSetAsync(RedisSessionStore.SessionKey(RedisSessionStore.HashToken(token)), """{"UserId":1,"Role":"User"}""");

        Assert.False((await _store.GetAndSlideAsync(token))!.SetupPending);
    }

    [Fact]
    public async Task RevokeAsync_OneOfTwoSessions_EndsOnlyThatOne()
    {
        var signedOut = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var kept = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);

        await _store.RevokeAsync(Alice, signedOut.SessionHash);

        Assert.Null(await _store.GetAndSlideAsync(signedOut.Token));
        Assert.NotNull(await _store.GetAndSlideAsync(kept.Token));
        Assert.Equal([kept.SessionHash], (await Db.SetMembersAsync(RedisSessionStore.UserSessionsKey(Alice))).Select(h => h.ToString()));
    }

    [Fact]
    public async Task RevokeAllAsync_UserWithTwoSessions_EndsBothAndLeavesOtherUsers()
    {
        var first = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var second = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var bobs = await _store.CreateAsync(Bob, UserRoles.User, setupPending: false);

        await _store.RevokeAllAsync(Alice);

        Assert.Null(await _store.GetAndSlideAsync(first.Token));
        Assert.Null(await _store.GetAndSlideAsync(second.Token));
        Assert.False(await Db.KeyExistsAsync(RedisSessionStore.UserSessionsKey(Alice)));
        Assert.NotNull(await _store.GetAndSlideAsync(bobs.Token));
    }

    [Fact]
    public async Task RevokeOthersAsync_ThreeSessions_KeepsOnlyTheNamedOne()
    {
        var kept = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var other = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var another = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        var bobs = await _store.CreateAsync(Bob, UserRoles.User, setupPending: false);

        await _store.RevokeOthersAsync(Alice, kept.SessionHash);

        Assert.NotNull(await _store.GetAndSlideAsync(kept.Token));
        Assert.Null(await _store.GetAndSlideAsync(other.Token));
        Assert.Null(await _store.GetAndSlideAsync(another.Token));
        Assert.Equal([kept.SessionHash], (await Db.SetMembersAsync(RedisSessionStore.UserSessionsKey(Alice))).Select(h => h.ToString()));
        Assert.NotNull(await _store.GetAndSlideAsync(bobs.Token));
    }

    [Fact]
    public async Task RevokeAllAsync_UserWithNoSessions_DoesNothing()
    {
        await _store.RevokeAllAsync(Alice);

        Assert.False(await Db.KeyExistsAsync(RedisSessionStore.UserSessionsKey(Alice)));
    }

    [Fact]
    public async Task CreateAsync_ExpiredSessionInUserSet_RemovesItsEntry()
    {
        var expired = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);
        // What Redis does when the idle timeout passes.
        await Db.KeyDeleteAsync(RedisSessionStore.SessionKey(expired.SessionHash));

        var current = await _store.CreateAsync(Alice, UserRoles.User, setupPending: false);

        var members = await Db.SetMembersAsync(RedisSessionStore.UserSessionsKey(Alice));
        Assert.Equal([current.SessionHash], members.Select(h => h.ToString()));
    }
}
