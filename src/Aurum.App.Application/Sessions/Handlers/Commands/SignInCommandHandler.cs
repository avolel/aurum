using Aurum.App.Application.Sessions.Commands;
using Aurum.App.DTOs.Sessions;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Constants;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Aurum.App.Application.Sessions.Handlers.Commands;

/// <summary>
/// Checks the password, counts failures, locks after <see cref="AuthConstants.MaxFailedLogins"/> in a
/// row, lifts an Admin's automatic lock once it has run out, and starts a session.
/// </summary>
/// <remarks>
/// Runs inside <c>TransactionBehavior</c>, which commits after this returns. The user's changes are
/// written inside that transaction, and the row stays locked until the commit (<c>FOR UPDATE</c>), so
/// a lock or deactivate of this user waits for the commit and then finds and ends the session
/// created here. The session is
/// written before the commit: if the commit then fails, the client never receives the token and the
/// session can't be used.
/// </remarks>
public sealed class SignInCommandHandler(
    IUserRepository users,
    IPasswordService passwords,
    ISessionStore sessions,
    TimeProvider clock,
    IAppLogService<SignInCommandHandler> appLogService)
    : IRequestHandler<SignInCommand, SessionDto?>
{
    public async Task<SessionDto?> Handle(SignInCommand command, CancellationToken ct)
    {
        var user = await users.GetByUserNameForUpdateAsync(command.UserName, ct);
        // The user may be null if the name is unknown, but the password check still runs to avoid timing attacks.
        if (user is null)
        {
            // Costs the same as a real check, so the reply time doesn't say the name is unknown.
            passwords.Hash(command.Password);
            return null;
        }

        var now = clock.GetUtcNow();

        // Only an Admin's automatic lock has an end time; a manual lock never runs out.
        var state = user;
        if (state.Status == UserStatuses.Locked && state.LockedUntil is { } until && until <= now)
        {
            state = state with { Status = UserStatuses.Active, LockedUntil = null, FailedLoginCount = 0 };
        }

        // Checked before the status, so refusing a locked or deactivated account takes as long as a wrong password.
        var passwordMatches = passwords.Verify(user.PasswordHash, command.Password);

        // Failures while locked are not counted: the account is already refused.
        if (state.Status != UserStatuses.Active)
        {
            return null;
        }

        if (!passwordMatches)
        {
            await RecordFailureAsync(state, now, ct);
            return null;
        }

        // Written only on a change, so a clean sign-in doesn't touch the row.
        var signedIn = state with { FailedLoginCount = 0 };
        if (signedIn != user)
        {
            await SaveAsync(signedIn, ct);
        }

        var session = await sessions.CreateAsync(user.Id, user.Role, setupPending: user.MustChangePassword, ct);
        return new SessionDto(session.Token, session.ExpiresAt);
    }

    private async Task RecordFailureAsync(UserCredentials user, DateTimeOffset now, CancellationToken ct)
    {
        var failed = user with { FailedLoginCount = user.FailedLoginCount + 1 };
        if (failed.FailedLoginCount < AuthConstants.MaxFailedLogins)
        {
            await SaveAsync(failed, ct);
            return;
        }

        failed = failed with
        {
            Status = UserStatuses.Locked,
            LockedUntil = user.Role == UserRoles.Admin ? now + AuthConstants.AdminAutoLockDuration : null,
        };
        await SaveAsync(failed, ct);

        // Only an Active user may hold a session. The row is already changed and still locked, so no
        // sign-in can add one between this and the commit.
        await sessions.RevokeAllAsync(user.Id, ct);

        var unlocks = failed.LockedUntil is { } until ? $"; unlocks at {until:O}" : "; an Admin must unlock it";
        _ = appLogService.LogAsync(
            LogType.SecurityLog, "AccountAutoLocked",
            $"User {user.Id} locked after {AuthConstants.MaxFailedLogins} failed sign-ins in a row{unlocks}.",
            401, level: LogLevel.Warning, ct: ct);
    }

    private Task SaveAsync(UserCredentials user, CancellationToken ct) =>
        users.SetStatusAsync(user.Id, user.Status, user.FailedLoginCount, user.LockedUntil, ct);
}
