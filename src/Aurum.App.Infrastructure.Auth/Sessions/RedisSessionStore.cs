using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aurum.App.SharedKernel.Constants;
using StackExchange.Redis;

namespace Aurum.App.Infrastructure.Auth.Sessions;

/// <summary>
/// Two kinds of key: <c>aurum:session:{hash}</c> holds the user id, role and whether setup is
/// pending, with the idle timeout as its expiry; <c>aurum:user-sessions:{userId}</c> is the set of that user's hashes, so every
/// session can be ended at once.
/// </summary>
/// <remarks>
/// StackExchange.Redis takes no <see cref="CancellationToken"/>; its own timeout bounds each call,
/// so <c>ct</c> is checked only before starting.
/// </remarks>
internal sealed class RedisSessionStore(IConnectionMultiplexer redis, TimeProvider clock) : ISessionStore
{
    internal static RedisKey SessionKey(string sessionHash) => $"aurum:session:{sessionHash}";

    internal static RedisKey UserSessionsKey(long userId) => $"aurum:user-sessions:{userId}";

    public async Task<CreatedSession> CreateAsync(long userId, string role, bool setupPending, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var hash = HashToken(token);
        var db = redis.GetDatabase();
        var userSessions = UserSessionsKey(userId);

        await PruneExpiredAsync(db, userSessions);

        // One transaction, so a session never exists without its entry in the user's set: without
        // the entry, RevokeAllAsync would miss it.
        var transaction = db.CreateTransaction();
        _ = transaction.StringSetAsync(
            SessionKey(hash),
            JsonSerializer.Serialize(new StoredSession(userId, role, setupPending)),
            AuthConstants.SessionIdleTimeout);
        _ = transaction.SetAddAsync(userSessions, hash);
        await transaction.ExecuteAsync();

        return new CreatedSession(token, hash, clock.GetUtcNow() + AuthConstants.SessionIdleTimeout);
    }

    public async Task<ActiveSession?> GetAndSlideAsync(string token, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var hash = HashToken(token);

        // GETEX: reads and restarts the expiry in one command, so the session can't expire in between.
        var value = await redis.GetDatabase().StringGetSetExpiryAsync(SessionKey(hash), AuthConstants.SessionIdleTimeout);
        if (value.IsNull)
        {
            return null;
        }

        var stored = JsonSerializer.Deserialize<StoredSession>(value.ToString())!;
        return new ActiveSession(stored.UserId, stored.Role, hash, stored.SetupPending);
    }

    public async Task FinishSetupAsync(string sessionHash, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var db = redis.GetDatabase();
        var value = await db.StringGetAsync(SessionKey(sessionHash));
        if (value.IsNull)
        {
            return;
        }

        var stored = JsonSerializer.Deserialize<StoredSession>(value.ToString())!;

        // When.Exists: a sign-out since the read above must not be undone by this write.
        await db.StringSetAsync(
            SessionKey(sessionHash),
            JsonSerializer.Serialize(stored with { SetupPending = false }),
            expiry: null,
            keepTtl: true,
            when: When.Exists);
    }

    public async Task RevokeAsync(long userId, string sessionHash, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var transaction = redis.GetDatabase().CreateTransaction();
        _ = transaction.KeyDeleteAsync(SessionKey(sessionHash));
        _ = transaction.SetRemoveAsync(UserSessionsKey(userId), sessionHash);
        await transaction.ExecuteAsync();
    }

    public Task RevokeAllAsync(long userId, CancellationToken ct = default) =>
        RevokeAllExceptAsync(userId, keepSessionHash: null, ct);

    public Task RevokeOthersAsync(long userId, string keepSessionHash, CancellationToken ct = default) =>
        RevokeAllExceptAsync(userId, keepSessionHash, ct);

    private async Task RevokeAllExceptAsync(long userId, string? keepSessionHash, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var db = redis.GetDatabase();
        var userSessions = UserSessionsKey(userId);
        var hashes = (await db.SetMembersAsync(userSessions)).Where(h => h != keepSessionHash).ToArray();
        if (hashes.Length == 0)
        {
            return;
        }

        // Removes only the hashes just read, not the whole set: a session created after the read
        // keeps its entry, so a later revoke still finds it.
        var transaction = db.CreateTransaction();
        _ = transaction.KeyDeleteAsync(hashes.Select(h => SessionKey(h.ToString())).ToArray());
        _ = transaction.SetRemoveAsync(userSessions, hashes);
        await transaction.ExecuteAsync();
    }

    internal static string HashToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    // The set has no expiry of its own, so it can't vanish while a session in it is still alive.
    // Entries for sessions that expired are removed here instead, at each sign-in.
    private static async Task PruneExpiredAsync(IDatabase db, RedisKey userSessions)
    {
        foreach (var hash in await db.SetMembersAsync(userSessions))
        {
            if (!await db.KeyExistsAsync(SessionKey(hash.ToString())))
            {
                await db.SetRemoveAsync(userSessions, hash);
            }
        }
    }

    // A session stored before SetupPending existed has no such value, and reads as false.
    private sealed record StoredSession(long UserId, string Role, bool SetupPending);
}
