using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Commands;

/// <remarks>
/// Takes the user-administration lock, then the user's row (<c>FOR UPDATE</c>), always in that order.
/// The first stops two Admins each removing the other; the second makes a sign-in under way finish
/// first, so its session is ended here.
/// </remarks>
public sealed class SetUserStatusCommandHandler(IUserRepository users, ISessionStore sessions, TimeProvider clock)
    : IRequestHandler<SetUserStatusCommand, UserCommandOutcome>
{
    public async Task<UserCommandOutcome> Handle(SetUserStatusCommand command, CancellationToken ct)
    {
        await users.LockUserAdministrationAsync(ct);

        var user = await users.GetByIdForUpdateAsync(command.UserId, ct);
        if (user is null)
        {
            return UserCommandOutcome.NotFound;
        }

        // Reactivating is the only way out of Deactivated.
        if (user.Status == UserStatuses.Deactivated && command.Status != UserStatuses.Active)
        {
            return UserCommandOutcome.Deactivated;
        }

        // The count still includes this user: it is taken before the write below.
        if (user.Role == UserRoles.Admin && user.Status == UserStatuses.Active && command.Status != UserStatuses.Active
            && await users.CountActiveAdminsAsync(ct) <= 1)
        {
            return UserCommandOutcome.LastActiveAdmin;
        }

        // Each write clears an automatic Admin lock's end time too: a manual lock never runs out.
        if (command.Status == UserStatuses.Active)
        {
            await users.SetStatusAsync(user.Id, UserStatuses.Active, failedLoginCount: 0, lockedUntil: null, ct);
            return UserCommandOutcome.Done;
        }

        if (command.Status == UserStatuses.Deactivated)
        {
            await users.DeactivateAsync(user.Id, clock.GetUtcNow(), ct);
        }
        else
        {
            await users.SetStatusAsync(user.Id, command.Status, user.FailedLoginCount, lockedUntil: null, ct);
        }

        // Only an Active user may hold a session.
        await sessions.RevokeAllAsync(user.Id, ct);
        return UserCommandOutcome.Done;
    }
}
