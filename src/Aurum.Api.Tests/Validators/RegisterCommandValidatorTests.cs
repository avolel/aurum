using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Validators;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.Api.Tests.Validators;

public class RegisterCommandValidatorTests
{
    private const string Password = "a long enough password";

    private readonly RegisterCommandValidator _validator = new();

    private static RegisterCommand Command(string userName = "alice", string password = Password, string? role = null) =>
        new(userName, password, role, CallerRole: null);

    private async Task<string> SingleErrorPropertyAsync(RegisterCommand command) =>
        Assert.Single((await _validator.ValidateAsync(command)).Errors).PropertyName;

    [Theory]
    [InlineData(null)]
    [InlineData(UserRoles.User)]
    [InlineData(UserRoles.Admin)]
    public async Task ValidateAsync_WithValidInput_Passes(string? role)
    {
        Assert.True((await _validator.ValidateAsync(Command(role: role))).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateAsync_WithEmptyUserName_Fails(string userName)
    {
        Assert.Equal(nameof(RegisterCommand.UserName), await SingleErrorPropertyAsync(Command(userName: userName)));
    }

    [Fact]
    public async Task ValidateAsync_UserNameAtMaxLength_PassesAndOneOverFails()
    {
        // Surrounding spaces don't count: the name is stored trimmed.
        var atMax = " " + new string('a', UserConstants.MaxUserNameLength) + " ";
        Assert.True((await _validator.ValidateAsync(Command(userName: atMax))).IsValid);

        Assert.Equal(nameof(RegisterCommand.UserName),
            await SingleErrorPropertyAsync(Command(userName: new string('a', UserConstants.MaxUserNameLength + 1))));
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyPassword_FailsOnce()
    {
        Assert.Equal(nameof(RegisterCommand.Password), await SingleErrorPropertyAsync(Command(password: "")));
    }

    [Fact]
    public async Task ValidateAsync_PasswordAtMinLength_PassesAndOneShortFails()
    {
        Assert.True((await _validator.ValidateAsync(Command(password: new string('p', AuthConstants.MinPasswordLength)))).IsValid);

        Assert.Equal(nameof(RegisterCommand.Password),
            await SingleErrorPropertyAsync(Command(password: new string('p', AuthConstants.MinPasswordLength - 1))));
    }

    [Fact]
    public async Task ValidateAsync_PasswordAtMaxLength_PassesAndOneOverFails()
    {
        Assert.True((await _validator.ValidateAsync(Command(password: new string('p', AuthConstants.MaxPasswordLength)))).IsValid);

        Assert.Equal(nameof(RegisterCommand.Password),
            await SingleErrorPropertyAsync(Command(password: new string('p', AuthConstants.MaxPasswordLength + 1))));
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("Owner")]
    public async Task ValidateAsync_WithUnknownRole_Fails(string role)
    {
        Assert.Equal(nameof(RegisterCommand.Role), await SingleErrorPropertyAsync(Command(role: role)));
    }

    [Fact]
    public async Task ValidateAsync_RejectedPassword_NeverAppearsInTheExceptionText()
    {
        const string password = "short-S3cr";
        var result = await _validator.ValidateAsync(Command(password: password));

        Assert.False(result.IsValid);
        Assert.DoesNotContain(password, new ValidationException(result.Errors).ToString());
    }

    [Fact]
    public void ToString_AnyCommand_LeavesOutThePassword()
    {
        Assert.DoesNotContain(Password, Command().ToString());
    }
}
