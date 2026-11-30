using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.DTOs;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Entities.Users;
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
    public async Task Handle_ExistingUser_SetsPasswordAndEndsEverySession()
    {
        var user = new User
        {
            Id = UserId,
            UserName = "alice",
            NormalizedUserName = "ALICE",
            PasswordHash = "old",
            Role = UserRoles.User,
            Status = UserStatuses.Active,
        };
        _users.Setup(u => u.GetByIdForUpdateAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        Assert.Equal(UserCommandOutcome.Done, await SetAsync());

        Assert.True(_passwords.Verify(user.PasswordHash, New));
        _sessions.Verify(s => s.RevokeAllAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsNotFound()
    {
        Assert.Equal(UserCommandOutcome.NotFound, await SetAsync(userId: 99));

        _sessions.VerifyNoOtherCalls();
    }
}
