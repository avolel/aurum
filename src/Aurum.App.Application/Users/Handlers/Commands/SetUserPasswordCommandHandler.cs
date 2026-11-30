using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.DTOs;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Commands;

/// <remarks>Loads the user <c>FOR UPDATE</c> before ending sessions; see <c>IUserRepository</c>.</remarks>
public sealed class SetUserPasswordCommandHandler(IUserRepository users, IPasswordService passwords, ISessionStore sessions)
    : IRequestHandler<SetUserPasswordCommand, UserCommandOutcome>
{
    public async Task<UserCommandOutcome> Handle(SetUserPasswordCommand command, CancellationToken ct)
    {
        var user = await users.GetByIdForUpdateAsync(command.UserId, ct);
        if (user is null)
        {
            return UserCommandOutcome.NotFound;
        }

        user.PasswordHash = passwords.Hash(command.NewPassword);

        // Every session, so whoever held the old password is signed out everywhere.
        await sessions.RevokeAllAsync(user.Id, ct);
        return UserCommandOutcome.Done;
    }
}
