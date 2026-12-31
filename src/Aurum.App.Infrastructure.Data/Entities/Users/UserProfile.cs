using Aurum.App.SharedKernel.Entities;

namespace Aurum.App.Infrastructure.Data.Entities.Users;

/// <summary>Who the person behind an account is. At most one per user, and none until they fill it in.</summary>
public class UserProfile : AuditableEntity
{
    /// <summary>The primary key and the link to <see cref="User"/>, so a second profile is impossible.</summary>
    public long UserId { get; set; }

    public string FirstName { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string? DisplayName { get; set; }

    /// <summary>As typed. Neither unique nor verified, so never use it to sign in or reset a password.</summary>
    public string? Email { get; set; }
}
