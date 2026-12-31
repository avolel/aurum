using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Commands;

/// <remarks>
/// Loads the user <c>FOR UPDATE</c> first, so two setup requests at once can't both pass the check,
/// and a sign-in under way finishes before the other sessions are ended.
/// </remarks>
public sealed class CompleteSetupCommandHandler(IUserRepository users, IPasswordService passwords, ISessionStore sessions)
    : IRequestHandler<CompleteSetupCommand, UserCommandOutcome>
{
    public async Task<UserCommandOutcome> Handle(CompleteSetupCommand command, CancellationToken ct)
    {
        // The id comes from a live session, and sessions exist only for users, who are never deleted.
        var user = await users.GetByIdForUpdateAsync(command.UserId, ct)
            ?? throw new InvalidOperationException($"Signed-in user {command.UserId} does not exist.");

        // Setup never asks for the current password, so without this check a stolen session could
        // take over any account.
        if (!user.MustChangePassword)
        {
            return UserCommandOutcome.SetupNotNeeded;
        }

        if (passwords.Verify(user.PasswordHash, command.NewPassword))
        {
            return UserCommandOutcome.SamePassword;
        }

        await users.SetPasswordHashAsync(user.Id, passwords.Hash(command.NewPassword), mustChangePassword: false, ct);
        await users.SaveProfileAsync(user.Id, command.Profile, ct);
        await sessions.RevokeOthersAsync(user.Id, command.SessionHash, ct);

        // Last, so any failure above leaves the session blocked.
        await sessions.FinishSetupAsync(command.SessionHash, ct);
        return UserCommandOutcome.Done;
    }
}
