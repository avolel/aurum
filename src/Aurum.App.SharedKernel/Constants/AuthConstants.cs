namespace Aurum.App.SharedKernel.Constants;

public static class AuthConstants
{
    /// <summary>The authorization policy for Admin-only endpoints: <c>[Authorize(Policy = AdminPolicy)]</c>.</summary>
    public const string AdminPolicy = "Admin";

    /// <summary>The shortest new password accepted. Sign-in doesn't check it, so an old shorter one still works.</summary>
    public const int MinPasswordLength = 12;

    /// <summary>The longest password accepted. Hashing has to read all of it, so it is capped.</summary>
    public const int MaxPasswordLength = 128;

    /// <summary>Failed sign-ins in a row that lock the account.</summary>
    public const int MaxFailedLogins = 5;

    /// <summary>How long an Admin's automatic lock lasts. A normal user's lasts until an Admin lifts it.</summary>
    public static readonly TimeSpan AdminAutoLockDuration = TimeSpan.FromMinutes(15);

    /// <summary>A session ends after this long with no request; each request restarts the clock.</summary>
    public static readonly TimeSpan SessionIdleTimeout = TimeSpan.FromHours(8);
}
