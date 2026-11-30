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

public class ChangeOwnPasswordCommandHandlerTests
{
    private const long UserId = 7;
    private const string Current = "the current password";
    private const string New = "the brand new password";
    private static readonly string SessionHash = new('a', 64);

    // Hashing is deliberately slow, so the tests share one hash.
    private static readonly string CurrentHash = new PasswordService().Hash(Current);

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ISessionStore> _sessions = new();
    private readonly PasswordService _passwords = new();
    private readonly User _user = new()
    {
        Id = UserId,
        UserName = "alice",
        NormalizedUserName = "ALICE",
        PasswordHash = CurrentHash,
        Role = UserRoles.User,
        Status = UserStatuses.Active,
    };

    public ChangeOwnPasswordCommandHandlerTests() =>
        _users.Setup(u => u.GetByIdForUpdateAsync(UserId, It.IsAny<CancellationToken>())).ReturnsAsync(_user);

    private Task<UserCommandOutcome> ChangeAsync(string currentPassword, long userId = UserId) =>
        new ChangeOwnPasswordCommandHandler(_users.Object, _passwords, _sessions.Object)
            .Handle(new ChangeOwnPasswordCommand(userId, SessionHash, currentPassword, New), CancellationToken.None);

    [Fact]
    public async Task Handle_CorrectCurrentPassword_ChangesItAndEndsOtherSessionsOnly()
    {
        Assert.Equal(UserCommandOutcome.Done, await ChangeAsync(Current));

        Assert.True(_passwords.Verify(_user.PasswordHash, New));
        Assert.False(_passwords.Verify(_user.PasswordHash, Current));
        _sessions.Verify(s => s.RevokeOthersAsync(UserId, SessionHash, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(s => s.RevokeAllAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WrongCurrentPassword_ReturnsWrongPasswordAndChangesNothing()
    {
        Assert.Equal(UserCommandOutcome.WrongPassword, await ChangeAsync("not the password"));

        Assert.Equal(CurrentHash, _user.PasswordHash);
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_SignedInUserMissing_Throws()
    {
        // A session exists only for a user, and users are never deleted: this is a bug, not a 404.
        await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeAsync(Current, userId: 99));
    }
}
