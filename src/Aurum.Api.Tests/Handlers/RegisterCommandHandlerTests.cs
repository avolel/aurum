using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.DTOs;
using Aurum.App.Application.Users.Handlers.Commands;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Data.Entities.Users;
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
    private User? _added;

    public RegisterCommandHandlerTests()
    {
        _users.Setup(u => u.LockUserAdministrationAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _calls.Add("lock")).Returns(Task.CompletedTask);
        _users.Setup(u => u.Add(It.IsAny<User>())).Callback<User>(user => _added = user);
        UsersExist(false);
    }

    private void UsersExist(bool exist) =>
        _users.Setup(u => u.AnyAsync(It.IsAny<CancellationToken>())).Callback(() => _calls.Add("any")).ReturnsAsync(exist);

    private Task<RegisterResult> RegisterAsync(string? role = null, string? callerRole = null, string userName = "alice") =>
        new RegisterCommandHandler(_users.Object, _passwords, _unitOfWork.Object)
            .Handle(new RegisterCommand(userName, Password, role, callerRole), CancellationToken.None);

    private void VerifyNothingAdded()
    {
        _users.Verify(u => u.Add(It.IsAny<User>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_NoUsersYet_AnonymousCallerBecomesAdminWhateverRoleAsked()
    {
        var result = await RegisterAsync(role: UserRoles.User, userName: "  Alice ");

        Assert.Equal(UserCommandOutcome.Done, result.Outcome);
        Assert.NotNull(_added);
        Assert.Equal((UserRoles.Admin, UserStatuses.Active), (_added.Role, _added.Status));
        Assert.Equal(("Alice", "ALICE"), (_added.UserName, _added.NormalizedUserName));
        Assert.True(_passwords.Verify(_added.PasswordHash, Password));
        Assert.Equal(UserRoles.Admin, result.User!.Role);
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
    public async Task Handle_UsersExistAndCallerIsAdmin_CreatesTheAskedRole(string? asked, string expected)
    {
        UsersExist(true);

        var result = await RegisterAsync(role: asked, callerRole: UserRoles.Admin);

        Assert.Equal(UserCommandOutcome.Done, result.Outcome);
        Assert.Equal(expected, _added!.Role);
    }

    [Fact]
    public async Task Handle_NameTaken_ReturnsNameTakenAndAddsNothing()
    {
        UsersExist(true);
        _users.Setup(u => u.UserNameExistsAsync("alice", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await RegisterAsync(callerRole: UserRoles.Admin);

        Assert.Equal(UserCommandOutcome.NameTaken, result.Outcome);
        VerifyNothingAdded();
    }
}
