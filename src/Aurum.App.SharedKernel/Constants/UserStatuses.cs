namespace Aurum.App.SharedKernel.Constants;

/// <summary>The values stored in <c>users.Status</c>. Only an Active user may hold a session.</summary>
public static class UserStatuses
{
    public const string Active = "Active";
    public const string Locked = "Locked";

    /// <summary>Users are never deleted, only deactivated. An Admin can set one back to Active.</summary>
    public const string Deactivated = "Deactivated";
}
