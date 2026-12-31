using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Commands;

/// <remarks>
/// Loads the user <c>FOR UPDATE</c> before ending sessions, so a sign-in with the old password that
/// is under way either finishes first (and its session is ended here) or waits and then fails.
/// </remarks>
public sealed class ChangeOwnPasswordCommandHandler(IUserRepository users, IPasswordService passwords, ISessionStore sessions)
    : IRequestHandler<ChangeOwnPasswordCommand, UserCommandOutcome>
{
    public async Task<UserCommandOutcome> Handle(ChangeOwnPasswordCommand command, CancellationToken ct)
    {
        // The id comes from a live session, and sessions exist only for users, who are never deleted.
        var user = await users.GetByIdForUpdateAsync(command.UserId, ct)
            ?? throw new InvalidOperationException($"Signed-in user {command.UserId} does not exist.");

        if (!passwords.Verify(user.PasswordHash, command.CurrentPassword))
        {
            return UserCommandOutcome.WrongPassword;
        }

        await users.SetPasswordHashAsync(user.Id, passwords.Hash(command.NewPassword), mustChangePassword: false, ct);
        await sessions.RevokeOthersAsync(user.Id, command.SessionHash, ct);
        return UserCommandOutcome.Done;
    }
}
