using Aurum.App.Application.Common.CQRS;
using Aurum.App.DTOs.Users;

namespace Aurum.App.Application.Users.Commands;

/// <summary>
/// An Admin sets a user's password, which that user must then change at their next sign-in. No current
/// password needed; every session of that user ends.
/// </summary>
/// <remarks>Admin-only is enforced by the endpoint's policy, not here.</remarks>
public sealed record SetUserPasswordCommand(long UserId, string NewPassword) : ICommand<UserCommandOutcome>
{
    // A record prints every property; this keeps the password out of anything that prints the command.
    public override string ToString() => $"{nameof(SetUserPasswordCommand)} {{ UserId = {UserId} }}";
}
