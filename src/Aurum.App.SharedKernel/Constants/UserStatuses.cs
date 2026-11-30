namespace Aurum.App.SharedKernel.Constants;

/// <summary>The values stored in <c>users.Status</c>. Only an Active user may hold a session.</summary>
public static class UserStatuses
{
    public const string Active = "Active";
    public const string Locked = "Locked";

    /// <summary>Users are never deleted; this is the end state.</summary>
    public const string Deactivated = "Deactivated";
}
