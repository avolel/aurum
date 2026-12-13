using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.Logging;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Aurum.App.Application.Sessions.Handlers.Commands;

/// <summary>
/// Ends every session but the caller's own: other users, other Admins and the caller's other devices (D-38).
/// </summary>
/// <remarks>
/// Takes the user-administration lock, then every user row (<c>FOR UPDATE</c>, in id order), the
/// same order as <c>SetUserStatusCommandHandler</c>. A sign-in under way holds its row, so it finishes
/// first and its new session is ended here.
/// </remarks>
public sealed class SignOutEveryoneCommandHandler(
    IUserRepository users,
    ISessionStore sessions,
    IAppLogService<SignOutEveryoneCommandHandler> appLogService)
    : IRequestHandler<SignOutEveryoneCommand, Unit>
{
    public async Task<Unit> Handle(SignOutEveryoneCommand command, CancellationToken ct)
    {
        await users.LockUserAdministrationAsync(ct);
        var ids = await users.GetAllIdsForUpdateAsync(ct);

        foreach (var id in ids)
        {
            if (id == command.UserId)
            {
                await sessions.RevokeOthersAsync(id, command.SessionHash, ct);
            }
            else
            {
                await sessions.RevokeAllAsync(id, ct);
            }
        }

        _ = appLogService.LogAsync(
            LogType.SecurityLog, "AllSessionsEnded",
            $"User {command.UserId} ended the sessions of all {ids.Count} users but their own request's.",
            200, level: LogLevel.Warning, ct: ct);
        return Unit.Value;
    }
}
