namespace Aurum.App.DTOs.Users;

/// <summary>
/// How a user command ended. Refusals are results, not exceptions: the controller maps each to a
/// status code, and the transaction still commits (nothing was changed on a refusal).
/// </summary>
public enum UserCommandOutcome
{
    Done,

    /// <summary>No user with that id.</summary>
    NotFound,

    /// <summary>Register after the first account, by a caller who is not an Admin.</summary>
    Forbidden,

    /// <summary>Register with a name already in use, ignoring case.</summary>
    NameTaken,

    /// <summary>Changing your own password with the wrong current one.</summary>
    WrongPassword,

    /// <summary>Locking or deactivating the only active Admin, which would leave nobody to unlock anyone.</summary>
    LastActiveAdmin,

    /// <summary>Any status change on a deactivated user except back to Active.</summary>
    Deactivated,

    /// <summary>First-login setup on an account that isn't waiting for it.</summary>
    SetupNotNeeded,

    /// <summary>First-login setup with the temporary password as the new one.</summary>
    SamePassword,
}

/// <param name="User">Set only when <paramref name="Outcome"/> is <see cref="UserCommandOutcome.Done"/>.</param>
public sealed record RegisterResult(UserCommandOutcome Outcome, UserDto? User = null);
