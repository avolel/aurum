using Aurum.App.Application.Common.CQRS;
using Aurum.App.DTOs.Users;

namespace Aurum.App.Application.Users.Commands;

/// <summary>
/// A user whose password was chosen by an Admin picks their own and saves their profile, in one step.
/// Every other session ends; this one stays, and stops being blocked.
/// </summary>
/// <param name="UserId">From the request's claims, never the body.</param>
/// <param name="SessionHash">The <c>sid</c> claim: the session to keep.</param>
public sealed record CompleteSetupCommand(long UserId, string SessionHash, string NewPassword, UserProfileDto Profile)
    : ICommand<UserCommandOutcome>
{
    // A record prints every property; this keeps the password out of anything that prints the command.
    public override string ToString() => $"{nameof(CompleteSetupCommand)} {{ UserId = {UserId} }}";
}
