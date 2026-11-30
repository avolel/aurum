using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.DTOs;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Entities.Users;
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

    public SetUserStatusCommandHandlerTests()
    {
        _users.Setup(u => u.LockUserAdministrationAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("lock")).Returns(Task.CompletedTask);
        ActiveAdmins(2);
    }

    private void ActiveAdmins(int count) =>
        _users.Setup(u => u.CountActiveAdminsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(count);

    private User Existing(string role = UserRoles.User, string status = UserStatuses.Active,
        int failedLogins = 0, DateTimeOffset? lockedUntil = null)
    {
        var user = new User
        {
            Id = UserId,
            UserName = "alice",
            NormalizedUserName = "ALICE",
            PasswordHash = "hash",
            Role = role,
            Status = status,
            FailedLoginCount = failedLogins,
            LockedUntil = lockedUntil,
        };
        _users.Setup(u => u.GetByIdForUpdateAsync(UserId, It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("row")).ReturnsAsync(user);
        return user;
    }

    private Task<UserCommandOutcome> SetAsync(string status, long userId = UserId) =>
        new SetUserStatusCommandHandler(_users.Object, _sessions.Object, _clock)
            .Handle(new SetUserStatusCommand(userId, status), CancellationToken.None);

    private void VerifySessionsEnded() =>
        _sessions.Verify(s => s.RevokeAllAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);

    [Fact]
    public async Task Handle_Lock_LocksWithNoEndTimeAndEndsSessions()
    {
        var user = Existing();

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Locked));

        Assert.Equal(UserStatuses.Locked, user.Status);
        Assert.Null(user.LockedUntil);
        VerifySessionsEnded();
    }

    [Fact]
    public async Task Handle_LockAnAutoLockedAdmin_ClearsTheEndTimeSoItNeverRunsOut()
    {
        var user = Existing(UserRoles.Admin, UserStatuses.Locked, lockedUntil: _clock.GetUtcNow().AddMinutes(10));

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Locked));

        Assert.Null(user.LockedUntil);
    }

    [Fact]
    public async Task Handle_Unlock_ClearsTheLockAndFailuresWithoutEndingSessions()
    {
        var user = Existing(UserRoles.Admin, UserStatuses.Locked, AuthConstants.MaxFailedLogins,
            lockedUntil: _clock.GetUtcNow().AddMinutes(10));

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Active));

        Assert.Equal((UserStatuses.Active, null, 0), (user.Status, user.LockedUntil, user.FailedLoginCount));
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_Deactivate_StampsTheTimeAndEndsSessions()
    {
        var user = Existing();

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Deactivated));

        Assert.Equal(UserStatuses.Deactivated, user.Status);
        Assert.Equal(_clock.GetUtcNow(), user.DeactivatedAt);
        VerifySessionsEnded();
    }

    [Theory]
    [InlineData(UserStatuses.Active)]
    [InlineData(UserStatuses.Locked)]
    [InlineData(UserStatuses.Deactivated)]
    public async Task Handle_DeactivatedUser_ReturnsDeactivatedAndChangesNothing(string status)
    {
        var user = Existing(status: UserStatuses.Deactivated);

        Assert.Equal(UserCommandOutcome.Deactivated, await SetAsync(status));

        Assert.Equal(UserStatuses.Deactivated, user.Status);
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsNotFound()
    {
        Assert.Equal(UserCommandOutcome.NotFound, await SetAsync(UserStatuses.Locked, userId: 99));
    }

    [Theory]
    [InlineData(UserStatuses.Locked)]
    [InlineData(UserStatuses.Deactivated)]
    public async Task Handle_OnlyActiveAdmin_ReturnsLastActiveAdminAndChangesNothing(string status)
    {
        var user = Existing(UserRoles.Admin);
        ActiveAdmins(1);

        Assert.Equal(UserCommandOutcome.LastActiveAdmin, await SetAsync(status));

        Assert.Equal(UserStatuses.Active, user.Status);
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_OneOfTwoActiveAdmins_CanBeLocked()
    {
        var user = Existing(UserRoles.Admin);
        ActiveAdmins(2);

        Assert.Equal(UserCommandOutcome.Done, await SetAsync(UserStatuses.Locked));

        Assert.Equal(UserStatuses.Locked, user.Status);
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
