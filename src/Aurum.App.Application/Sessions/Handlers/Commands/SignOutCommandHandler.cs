using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Infrastructure.Auth.Sessions;
using MediatR;

namespace Aurum.App.Application.Sessions.Handlers.Commands;

/// <summary>Ends the request's own session. The user's other sessions stay.</summary>
public sealed class SignOutCommandHandler(ISessionStore sessions) : IRequestHandler<SignOutCommand, Unit>
{
    public async Task<Unit> Handle(SignOutCommand command, CancellationToken ct)
    {
        await sessions.RevokeAsync(command.UserId, command.SessionHash, ct);
        return Unit.Value;
    }
}
