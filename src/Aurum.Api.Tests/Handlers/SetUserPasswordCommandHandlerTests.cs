using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Moq;

namespace Aurum.Api.Tests.Handlers;

public class SetUserPasswordCommandHandlerTests
{
    private const long UserId = 7;
    private const string New = "the brand new password";

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ISessionStore> _sessions = new();
    private readonly PasswordService _passwords = new();

    private Task<UserCommandOutcome> SetAsync(long userId = UserId) =>
        new SetUserPasswordCommandHandler(_users.Object, _passwords, _sessions.Object)
            .Handle(new SetUserPasswordCommand(userId, New), CancellationToken.None);

    [Fact]
    public async Task Handle_ExistingUser_SetsPasswordToBeChangedAndEndsEverySession()
    {
        _users.Setup(u => u.GetByIdForUpdateAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserCredentials(UserId, UserRoles.User, UserStatuses.Active, "old", 0, null, false));

        Assert.Equal(UserCommandOutcome.Done, await SetAsync());

        _users.Verify(u => u.SetPasswordHashAsync(
            UserId, It.Is<string>(hash => _passwords.Verify(hash, New)), true, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(s => s.RevokeAllAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsNotFound()
    {
        Assert.Equal(UserCommandOutcome.NotFound, await SetAsync(userId: 99));

        _users.Verify(u => u.SetPasswordHashAsync(
            It.IsAny<long>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        _sessions.VerifyNoOtherCalls();
    }
}
