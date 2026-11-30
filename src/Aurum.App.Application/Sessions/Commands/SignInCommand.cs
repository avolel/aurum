using Aurum.App.Application.Common.CQRS;
using Aurum.App.Application.Sessions.DTOs;

namespace Aurum.App.Application.Sessions.Commands;

/// <summary>
/// Signs in by name and password. Null for every refusal (unknown name, wrong password, locked,
/// deactivated), so the reply never says which one it was.
/// </summary>
/// <remarks>
/// A command, not a query: a failure updates the failure count and can lock the account, and the
/// refusal is a null result rather than an exception so the transaction still commits that count.
/// </remarks>
public sealed record SignInCommand(string UserName, string Password) : ICommand<SessionDto?>
{
    // A record prints every property; this keeps the password out of anything that prints the command.
    public override string ToString() => $"{nameof(SignInCommand)} {{ UserName = {UserName} }}";
}
