using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Moq;

namespace Aurum.Api.Tests.Handlers;

public class RegisterCommandHandlerTests
{
    private const string Password = "a long enough password";

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly PasswordService _passwords = new();
    private readonly List<string> _calls = [];
    private NewUser? _added;
    private bool _saved;

    public RegisterCommandHandlerTests()
    {
        _users.Setup(u => u.LockUserAdministrationAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("lock")).Returns(Task.CompletedTask);
        _users.Setup(u => u.Add(It.IsAny<NewUser>())).Callback<NewUser>(user => _added = user);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _saved = true).ReturnsAsync(1);

        // The name is free until the save, then reads back as the user just added.
        _users.Setup(u => u.FindByUserNameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _saved
                ? new UserDto(1, _added!.UserName, _added.Role, UserStatuses.Active, DateTimeOffset.UnixEpoch, false, null)
                : null);
        UsersExist(false);
    }

    private void UsersExist(bool exist) =>
        _users.Setup(u => u.AnyAsync(It.IsAny<CancellationToken>())).Callback(() => _calls.Add("any")).ReturnsAsync(exist);

    private Task<RegisterResult> RegisterAsync(string? role = null, string? callerRole = null, string userName = "alice") =>
        new RegisterCommandHandler(_users.Object, _passwords, _unitOfWork.Object)
            .Handle(new RegisterCommand(userName, Password, role, callerRole), CancellationToken.None);

    private void VerifyNothingAdded()
    {
        _users.Verify(u => u.Add(It.IsAny<NewUser>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_NoUsersYet_AnonymousCallerBecomesAdminWhateverRoleAsked()
    {
        var result = await RegisterAsync(role: UserRoles.User, userName: "  Alice ");

        Assert.Equal(UserCommandOutcome.Done, result.Outcome);
        Assert.NotNull(_added);
        Assert.Equal(("Alice", UserRoles.Admin), (_added.UserName, _added.Role));
        Assert.True(_passwords.Verify(_added.PasswordHash, Password));
        Assert.False(_added.MustChangePassword);
        Assert.Equal(("Alice", UserRoles.Admin), (result.User!.UserName, result.User.Role));
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_AnyCall_TakesTheAdministrationLockBeforeCheckingForUsers()
    {
        // Checking first would let two registers on an empty table both become Admin.
        await RegisterAsync();

        Assert.Equal(["lock", "any"], _calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(UserRoles.User)]
    public async Task Handle_UsersExistAndCallerNotAdmin_ReturnsForbidden(string? callerRole)
    {
        UsersExist(true);

        var result = await RegisterAsync(callerRole: callerRole);

        Assert.Equal(UserCommandOutcome.Forbidden, result.Outcome);
        VerifyNothingAdded();
    }

    [Theory]
    [InlineData(null, UserRoles.User)]
    [InlineData(UserRoles.User, UserRoles.User)]
    [InlineData(UserRoles.Admin, UserRoles.Admin)]
    public async Task Handle_UsersExistAndCallerIsAdmin_CreatesTheAskedRoleWithAPasswordToChange(string? asked, string expected)
    {
        UsersExist(true);

        var result = await RegisterAsync(role: asked, callerRole: UserRoles.Admin);

        Assert.Equal(UserCommandOutcome.Done, result.Outcome);
        Assert.Equal(expected, _added!.Role);
        Assert.True(_added.MustChangePassword);
    }

    [Fact]
    public async Task Handle_NameTaken_ReturnsNameTakenAndAddsNothing()
    {
        UsersExist(true);
        _users.Setup(u => u.FindByUserNameAsync("alice", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserDto(1, "alice", UserRoles.User, UserStatuses.Active, DateTimeOffset.UnixEpoch, false, null));

        var result = await RegisterAsync(callerRole: UserRoles.Admin);

        Assert.Equal(UserCommandOutcome.NameTaken, result.Outcome);
        VerifyNothingAdded();
    }
}
