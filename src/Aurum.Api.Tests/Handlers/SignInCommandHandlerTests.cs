using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Application.Sessions.Handlers.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.Logging;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace Aurum.Api.Tests.Handlers;

/// <remarks>
/// The real password hasher, a mocked repository and session store. The row lock is the
/// repository's job and is tested there (<c>UserRepositoryTests</c>).
/// </remarks>
public class SignInCommandHandlerTests
{
    private const string Password = "correct horse";
    private const long UserId = 7;

    // Hashing is deliberately slow, so the tests share one hash.
    private static readonly string PasswordHash = new PasswordService().Hash(Password);

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ISessionStore> _sessions = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
    private readonly ListAppLog<SignInCommandHandler> _log = new();
    private readonly SignInCommandHandler _handler;
    private (string Status, int FailedLogins, DateTimeOffset? LockedUntil)? _saved;

    public SignInCommandHandlerTests()
    {
        _users.Setup(u => u.SetStatusAsync(UserId, It.IsAny<string>(), It.IsAny<int>(), It.IsAny<DateTimeOffset?>(),
                It.IsAny<CancellationToken>()))
            .Callback<long, string, int, DateTimeOffset?, CancellationToken>(
                (_, status, failed, until, _) => _saved = (status, failed, until))
            .Returns(Task.CompletedTask);
        _sessions.Setup(s => s.CreateAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new CreatedSession("the-token", new string('a', 64), _clock.GetUtcNow().AddHours(8)));
        _handler = new SignInCommandHandler(_users.Object, new PasswordService(), _sessions.Object, _clock, _log);
    }

    private void Existing(string role = UserRoles.User, string status = UserStatuses.Active, int failedLogins = 0,
        DateTimeOffset? lockedUntil = null, bool mustChangePassword = false) =>
        _users.Setup(u => u.GetByUserNameForUpdateAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserCredentials(UserId, role, status, PasswordHash, failedLogins, lockedUntil, mustChangePassword));

    private Task<App.DTOs.Sessions.SessionDto?> SignInAsync(string password = Password) =>
        _handler.Handle(new SignInCommand("alice", password), CancellationToken.None);

    private void VerifyNoSessionCreated() =>
        _sessions.Verify(s => s.CreateAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);

    [Fact]
    public async Task Handle_PasswordMustChange_StartsASessionWithSetupPending()
    {
        Existing(mustChangePassword: true);

        Assert.NotNull(await SignInAsync());

        _sessions.Verify(s => s.CreateAsync(UserId, UserRoles.User, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_CorrectPassword_ReturnsSessionAndResetsFailures()
    {
        Existing(role: UserRoles.Admin, failedLogins: 3);

        var session = await SignInAsync();

        Assert.NotNull(session);
        Assert.Equal("the-token", session.Token);
        Assert.Equal((UserStatuses.Active, 0, null), _saved);
        _sessions.Verify(s => s.CreateAsync(UserId, UserRoles.Admin, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_CorrectPasswordNoFailures_WritesNothing()
    {
        // Nothing changed, so the row isn't touched and UpdatedAt keeps its value.
        Existing();

        Assert.NotNull(await SignInAsync());

        Assert.Null(_saved);
    }

    [Fact]
    public async Task Handle_WrongPassword_ReturnsNullAndCountsTheFailure()
    {
        Existing(failedLogins: 1);

        Assert.Null(await SignInAsync("wrong"));

        Assert.Equal((UserStatuses.Active, 2, null), _saved);
        VerifyNoSessionCreated();
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsNullAndCreatesNoSession()
    {
        Assert.Null(await _handler.Handle(new SignInCommand("nobody", Password), CancellationToken.None));

        VerifyNoSessionCreated();
    }

    [Fact]
    public async Task Handle_LastAllowedFailureForUser_LocksUntilAnAdminUnlocksAndEndsSessions()
    {
        Existing(failedLogins: AuthConstants.MaxFailedLogins - 1);

        Assert.Null(await SignInAsync("wrong"));

        Assert.Equal((UserStatuses.Locked, AuthConstants.MaxFailedLogins, null), _saved);
        _sessions.Verify(s => s.RevokeAllAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_LastAllowedFailureForAdmin_LocksFor15MinutesEndsSessionsAndLogs()
    {
        Existing(role: UserRoles.Admin, failedLogins: AuthConstants.MaxFailedLogins - 1);

        Assert.Null(await SignInAsync("wrong"));

        Assert.Equal((UserStatuses.Locked, AuthConstants.MaxFailedLogins, _clock.GetUtcNow() + AuthConstants.AdminAutoLockDuration),
            _saved);
        _sessions.Verify(s => s.RevokeAllAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogType.SecurityLog, LogLevel.Warning, "AccountAutoLocked"), (entry.LogType, entry.Level, entry.Action));
    }

    [Fact]
    public async Task Handle_FailureBelowTheLimit_DoesNotEndSessions()
    {
        Existing(failedLogins: AuthConstants.MaxFailedLogins - 2);

        await SignInAsync("wrong");

        _sessions.Verify(s => s.RevokeAllAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(UserStatuses.Locked)]
    [InlineData(UserStatuses.Deactivated)]
    public async Task Handle_NotActiveWithCorrectPassword_ReturnsNull(string status)
    {
        Existing(status: status);

        Assert.Null(await SignInAsync());

        VerifyNoSessionCreated();
    }

    [Fact]
    public async Task Handle_LockedWithWrongPassword_DoesNotCountTheFailure()
    {
        Existing(status: UserStatuses.Locked, failedLogins: AuthConstants.MaxFailedLogins);

        await SignInAsync("wrong");

        Assert.Null(_saved);
    }

    [Fact]
    public async Task Handle_AdminLockJustRunOut_SignsInAndUnlocks()
    {
        Existing(UserRoles.Admin, UserStatuses.Locked, AuthConstants.MaxFailedLogins, lockedUntil: _clock.GetUtcNow());

        Assert.NotNull(await SignInAsync());

        Assert.Equal((UserStatuses.Active, 0, null), _saved);
    }

    [Fact]
    public async Task Handle_AdminLockNotRunOut_ReturnsNull()
    {
        Existing(UserRoles.Admin, UserStatuses.Locked, AuthConstants.MaxFailedLogins,
            lockedUntil: _clock.GetUtcNow().AddSeconds(1));

        Assert.Null(await SignInAsync());

        Assert.Null(_saved);
        VerifyNoSessionCreated();
    }

    [Fact]
    public async Task Handle_ManualLockOnAdmin_NeverRunsOut()
    {
        // A manual lock has no end time, however long ago it was set.
        Existing(UserRoles.Admin, UserStatuses.Locked, lockedUntil: null);
        _clock.Advance(TimeSpan.FromDays(365));

        Assert.Null(await SignInAsync());
    }

    [Fact]
    public async Task Handle_AdminLockRunOutThenWrongPassword_StartsCountingAgain()
    {
        Existing(UserRoles.Admin, UserStatuses.Locked, AuthConstants.MaxFailedLogins,
            lockedUntil: _clock.GetUtcNow().AddMinutes(-1));

        Assert.Null(await SignInAsync("wrong"));

        Assert.Equal((UserStatuses.Active, 1, null), _saved);
    }
}
