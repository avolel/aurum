using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Moq;

namespace Aurum.Api.Tests.Handlers;

public class CompleteSetupCommandHandlerTests
{
    private const long UserId = 7;
    private const string Temporary = "the temporary password";
    private const string New = "the brand new password";
    private static readonly string SessionHash = new('a', 64);
    private static readonly UserProfileDto Profile = new("Alice", "Smith", null, null);

    // Hashing is deliberately slow, so the tests share one hash.
    private static readonly string TemporaryHash = new PasswordService().Hash(Temporary);

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ISessionStore> _sessions = new();
    private readonly PasswordService _passwords = new();

    private void Existing(bool mustChangePassword) =>
        _users.Setup(u => u.GetByIdForUpdateAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserCredentials(UserId, UserRoles.User, UserStatuses.Active, TemporaryHash, 0, null, mustChangePassword));

    private Task<UserCommandOutcome> SetUpAsync(string newPassword = New) =>
        new CompleteSetupCommandHandler(_users.Object, _passwords, _sessions.Object)
            .Handle(new CompleteSetupCommand(UserId, SessionHash, newPassword, Profile), CancellationToken.None);

    private void VerifyNothingChanged()
    {
        _users.Verify(u => u.GetByIdForUpdateAsync(UserId, It.IsAny<CancellationToken>()), Times.Once);
        _users.VerifyNoOtherCalls();
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_SetupPending_SavesBothClearsTheFlagEndsOtherSessionsAndUnblocksThisOne()
    {
        Existing(mustChangePassword: true);

        Assert.Equal(UserCommandOutcome.Done, await SetUpAsync());

        _users.Verify(u => u.SetPasswordHashAsync(
            UserId, It.Is<string>(hash => _passwords.Verify(hash, New)), false, It.IsAny<CancellationToken>()), Times.Once);
        _users.Verify(u => u.SaveProfileAsync(UserId, Profile, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(s => s.RevokeOthersAsync(UserId, SessionHash, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.Verify(s => s.FinishSetupAsync(SessionHash, It.IsAny<CancellationToken>()), Times.Once);
        _sessions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_SetupNotPending_ReturnsSetupNotNeededAndChangesNothing()
    {
        // Setup never asks for the current password, so this is what stops a stolen session here.
        Existing(mustChangePassword: false);

        Assert.Equal(UserCommandOutcome.SetupNotNeeded, await SetUpAsync());

        VerifyNothingChanged();
    }

    [Fact]
    public async Task Handle_TemporaryPasswordAgain_ReturnsSamePasswordAndChangesNothing()
    {
        Existing(mustChangePassword: true);

        Assert.Equal(UserCommandOutcome.SamePassword, await SetUpAsync(Temporary));

        VerifyNothingChanged();
    }

    [Fact]
    public async Task Handle_SignedInUserMissing_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => SetUpAsync());
    }
}
