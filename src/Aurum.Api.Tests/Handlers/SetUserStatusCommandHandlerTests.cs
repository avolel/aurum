using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace Aurum.Api.Tests.Handlers;

public class SetUserStatusCommandHandlerTests
{
    private const long UserId = 7;

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ISessionStore> _sessions = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
    private readonly List<string> _calls = [];
    private (string Status, int FailedLogins, DateTimeOffset? LockedUntil)? _savedStatus;
    private DateTimeOffset? _deactivatedAt;

    public SetUserStatusCommandHandlerTests()
    {
        _users.Setup(u => u.LockUserAdministrationAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("lock")).Returns(Task.CompletedTask);
        _users.Setup(u => u.SetStatusAsync(UserId, It.IsAny<string>(), It.IsAny<int>(), It.IsAny<DateTimeOffset?>(),
                It.IsAny<CancellationToken>()))
            .Callback<long, string, int, DateTimeOffset?, CancellationToken>(
                (_, status, failed, until, _) => _savedStatus = (status, failed, until))
            .Returns(Task.CompletedTask);
        _users.Setup(u => u.DeactivateAsync(UserId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback<long, DateTimeOffset, CancellationToken>((_, at, _) => _deactivatedAt = at)
            .Returns(Task.CompletedTask);
        ActiveAdmins(2);
    }

    private void ActiveAdmins(int count) =>
        _users.Setup(u => u.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(count);

    private void Existing(string role = UserRoles.User, string status = UserStatuses.Active,
        int failedLogins = 0, DateTimeOffset? lockedUntil = null) =>
        _users.Setup(u => u.GetByIdForUpdateAsync(UserId, It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("row"))
            .ReturnsAsync(new UserCredentials(UserId, role, status, "hash", failedLogins, lockedUntil, false));

    private Task<UserCommandOutcome> SetAsync(string status, long userId = UserId) =>
        new SetUserStatusCommandHandler(_users.Object, _sessions.Object, _clock)
            .Handle(new SetUserStatusCommand(userId, status), CancellationToken.None);

    private void VerifySessionsEnded() =>
        _sessions.Verify(s => s.RevokeAllAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);

    private void VerifyNothingWritten()
    {
        Assert.Null(_savedStatus);
        Assert.Null(_deactivatedAt);
    }

    [Fact]
    public async Task Handle_Lock_LocksWithNoEndTimeKeepsFailuresAndEndsSessions()
    {
        Existing(failedLogins: 2);

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Locked));

        Assert.Equal((UserStatuses.Locked, 2, null), _savedStatus);
        VerifySessionsEnded();
    }

    [Fact]
    public async Task Handle_LockAnAutoLockedAdmin_ClearsTheEndTimeSoItNeverRunsOut()
    {
        Existing(UserRoles.Admin, UserStatuses.Locked, lockedUntil: _clock.GetUtcNow().AddMinutes(10));

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Locked));

        Assert.Null(_savedStatus!.Value.LockedUntil);
    }

    [Fact]
    public async Task Handle_Unlock_ClearsTheLockAndFailuresWithoutEndingSessions()
    {
        Existing(UserRoles.Admin, UserStatuses.Locked, AuthConstants.MaxFailedLogins,
            lockedUntil: _clock.GetUtcNow().AddMinutes(10));

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Active));

        Assert.Equal((UserStatuses.Active, 0, null), _savedStatus);
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_Deactivate_StampsTheTimeAndEndsSessions()
    {
        Existing();

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Deactivated));

        Assert.Equal(_clock.GetUtcNow(), _deactivatedAt);
        Assert.Null(_savedStatus);
        VerifySessionsEnded();
    }

    [Fact]
    public async Task Handle_Reactivate_SetsActiveAndClearsFailuresWithoutEndingSessions()
    {
        Existing(status: UserStatuses.Deactivated, failedLogins: 3);

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Active));

        Assert.Equal((UserStatuses.Active, 0, null), _savedStatus);
        _sessions.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(UserStatuses.Locked)]
    [InlineData(UserStatuses.Deactivated)]
    public async Task Handle_DeactivatedUser_ReturnsDeactivatedAndChangesNothing(string status)
    {
        Existing(status: UserStatuses.Deactivated);

        Assert.Equal(UserCommandOutcome.Deactivated, await SetAsync(status));

        VerifyNothingWritten();
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsNotFound()
    {
        Assert.Equal(UserCommandOutcome.NotFound, await SetAsync(UserStatuses.Locked, userId: 99));

        VerifyNothingWritten();
    }

    [Theory]
    [InlineData(UserStatuses.Locked)]
    [InlineData(UserStatuses.Deactivated)]
    public async Task Handle_OnlyActiveAdmin_ReturnsLastActiveAdminAndChangesNothing(string status)
    {
        Existing(UserRoles.Admin);
        ActiveAdmins(1);

        Assert.Equal(UserCommandOutcome.LastActiveAdmin, await SetAsync(status));

        VerifyNothingWritten();
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_OneOfTwoActiveAdmins_CanBeLocked()
    {
        Existing(UserRoles.Admin);
        ActiveAdmins(2);

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Locked));

        Assert.Equal(UserStatuses.Locked, _savedStatus!.Value.Status);
    }

    [Fact]
    public async Task Handle_AnyCall_TakesTheAdministrationLockBeforeTheRow()
    {
        // The same order everywhere, so two status changes can't each hold what the other waits for.
        Existing();

        await SetAsync(UserStatuses.Locked);

        Assert.Equal(["lock", "row"], _calls);
    }
}
