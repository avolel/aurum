using Aurum.App.Application.Common.CQRS;

namespace Aurum.App.Application.Sessions.Commands;

/// <summary>Ends one session. Both values come from the signed-in request's claims, never the body.</summary>
/// <param name="SessionHash">The <c>sid</c> claim: the token's hash, never the token.</param>
public sealed record SignOutCommand(long UserId, string SessionHash) : ICommand;
