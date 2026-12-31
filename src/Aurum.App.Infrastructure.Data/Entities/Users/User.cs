using Aurum.App.SharedKernel.Entities;

namespace Aurum.App.Infrastructure.Data.Entities.Users;

/// <summary>An account. Never deleted: <c>Status</c> becomes Deactivated instead.</summary>
public class User : AuditableEntity
{
    public long Id { get; set; }

    /// <summary>As the user typed it, kept for display.</summary>
    public string UserName { get; set; } = null!;

    /// <summary>
    /// <see cref="NormalizeUserName"/> of <see cref="UserName"/>. Unique, and what every lookup
    /// matches, so "Admin" and "admin" are one account.
    /// </summary>
    public string NormalizedUserName { get; set; } = null!;

    /// <summary>ASP.NET's <c>PasswordHasher</c> output. Never the password.</summary>
    public string PasswordHash { get; set; } = null!;

    /// <summary>A <c>UserRoles</c> value.</summary>
    public string Role { get; set; } = null!;

    /// <summary>A <c>UserStatuses</c> value.</summary>
    public string Status { get; set; } = null!;

    /// <summary>Failed sign-ins in a row. A successful sign-in sets it back to 0.</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>Set only for an Admin's automatic lock. Null on any other lock, which never expires.</summary>
    public DateTimeOffset? LockedUntil { get; set; }

    public DateTimeOffset? DeactivatedAt { get; set; }

    /// <summary>True while the password is one an Admin chose, so the user must pick their own.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Null until the user fills it in, and whenever the query didn't load it.</summary>
    public UserProfile? Profile { get; set; }

    /// <summary>The spelling stored in <see cref="NormalizedUserName"/>, the same rule ASP.NET Identity uses.</summary>
    public static string NormalizeUserName(string userName) => userName.Trim().ToUpperInvariant();
}
