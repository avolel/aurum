using Aurum.App.DTOs.Users;

namespace Aurum.App.Application.Users.Requests;

// The request bodies. Each holds only what the client may choose; user ids, the session hash and the
// caller's role come from the signed-in request's claims. A record prints every property, so the ones
// holding passwords override ToString.

/// <param name="Role">A <c>UserRoles</c> value; null means User. Ignored for the first account.</param>
public sealed record RegisterRequest(string UserName, string Password, string? Role)
{
    public override string ToString() => $"{nameof(RegisterRequest)} {{ UserName = {UserName}, Role = {Role} }}";
}

public sealed record ChangeOwnPasswordRequest(string CurrentPassword, string NewPassword)
{
    public override string ToString() => nameof(ChangeOwnPasswordRequest);
}

public sealed record CompleteSetupRequest(string NewPassword, UserProfileDto Profile)
{
    public override string ToString() => nameof(CompleteSetupRequest);
}

public sealed record SetUserPasswordRequest(string NewPassword)
{
    public override string ToString() => nameof(SetUserPasswordRequest);
}

/// <param name="Status">A <c>UserStatuses</c> value.</param>
public sealed record SetUserStatusRequest(string Status);
