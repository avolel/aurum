using Aurum.App.Application.Common.CQRS;

namespace Aurum.App.Application.Sessions.Commands;

/// <summary>
/// Ends every session of every user except the one that sent the request. Both values come from the
/// signed-in request's claims, never the body.
/// </summary>
/// <param name="SessionHash">The <c>sid</c> claim: the hash of the session to keep, never the token.</param>
public sealed record SignOutEveryoneCommand(long UserId, string SessionHash) : ICommand;
