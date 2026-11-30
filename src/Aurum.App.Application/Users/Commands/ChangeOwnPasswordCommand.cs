using Aurum.App.Application.Common.CQRS;
using Aurum.App.Application.Users.DTOs;

namespace Aurum.App.Application.Users.Commands;

/// <summary>
/// The signed-in user changes their own password. The current one is required, so a stolen session
/// alone can't take over the account. Every other session ends; this one stays.
/// </summary>
/// <param name="UserId">From the request's claims, never the body.</param>
/// <param name="SessionHash">The <c>sid</c> claim: the session to keep.</param>
public sealed record ChangeOwnPasswordCommand(long UserId, string SessionHash, string CurrentPassword, string NewPassword)
    : ICommand<UserCommandOutcome>
{
    // A record prints every property; this keeps both passwords out of anything that prints the command.
    public override string ToString() => $"{nameof(ChangeOwnPasswordCommand)} {{ UserId = {UserId} }}";
}
