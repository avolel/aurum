namespace Aurum.App.Infrastructure.Auth.Sessions;

/// <summary>
/// Sign-in sessions in Redis. Only the SHA-256 hash of a token is stored, so a Redis dump yields
/// no usable token. A session ends after <c>AuthConstants.SessionIdleTimeout</c> with no request.
/// </summary>
public interface ISessionStore
{
    /// <summary>Starts a session. The returned token is the only copy; it is never stored.</summary>
    /// <param name="setupPending">The user must finish first-login setup before using anything else.</param>
    Task<CreatedSession> CreateAsync(long userId, string role, bool setupPending, CancellationToken ct = default);

    /// <summary>The token's session with its idle timer restarted, or null if it has none.</summary>
    Task<ActiveSession?> GetAndSlideAsync(string token, CancellationToken ct = default);

    /// <summary>
    /// Marks the session's setup as finished, so the same token works everywhere. Does nothing if the
    /// session has ended: it never brings one back.
    /// </summary>
    Task FinishSetupAsync(string sessionHash, CancellationToken ct = default);

    /// <summary>Ends one session (sign out). Ending one that has already gone does nothing.</summary>
    Task RevokeAsync(long userId, string sessionHash, CancellationToken ct = default);

    /// <summary>Ends every session the user has: lock, deactivate and password changes.</summary>
    Task RevokeAllAsync(long userId, CancellationToken ct = default);

    /// <summary>Ends every session the user has but <paramref name="keepSessionHash"/>: changing your own password.</summary>
    Task RevokeOthersAsync(long userId, string keepSessionHash, CancellationToken ct = default);
}

/// <param name="Token">Goes to the client in the sign-in reply and nowhere else.</param>
/// <param name="SessionHash">What Redis and the session claim hold in place of the token.</param>
public sealed record CreatedSession(string Token, string SessionHash, DateTimeOffset ExpiresAt);

public sealed record ActiveSession(long UserId, string Role, string SessionHash, bool SetupPending);
