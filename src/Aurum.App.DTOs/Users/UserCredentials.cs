namespace Aurum.App.DTOs.Users;

/// <summary>
/// What sign-in and the user commands need to decide: the password hash, the lock state
/// and whether first-login setup is pending.
/// Internal to those handlers: never return it from a request or an endpoint (D-31).
/// </summary>
public sealed record UserCredentials(
    long Id,
    string Role,
    string Status,
    string PasswordHash,
    int FailedLoginCount,
    DateTimeOffset? LockedUntil,
    bool MustChangePassword);
