using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Application.Sessions.Validators;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.Api.Tests.Validators;

public class SignInCommandValidatorTests
{
    private readonly SignInCommandValidator _validator = new();

    [Fact]
    public async Task ValidateAsync_WithNameAndPassword_Passes()
    {
        Assert.True((await _validator.ValidateAsync(new SignInCommand("admin", "secret"))).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ValidateAsync_WithEmptyUserName_Fails(string userName)
    {
        var error = Assert.Single((await _validator.ValidateAsync(new SignInCommand(userName, "secret"))).Errors);
        Assert.Equal(nameof(SignInCommand.UserName), error.PropertyName);
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyPassword_Fails()
    {
        var error = Assert.Single((await _validator.ValidateAsync(new SignInCommand("admin", ""))).Errors);
        Assert.Equal(nameof(SignInCommand.Password), error.PropertyName);
    }

    [Fact]
    public async Task ValidateAsync_UserNameAtMaxLength_PassesAndOneOverFails()
    {
        Assert.True((await _validator.ValidateAsync(
            new SignInCommand(new string('a', UserConstants.MaxUserNameLength), "secret"))).IsValid);

        var error = Assert.Single((await _validator.ValidateAsync(
            new SignInCommand(new string('a', UserConstants.MaxUserNameLength + 1), "secret"))).Errors);
        Assert.Equal(nameof(SignInCommand.UserName), error.PropertyName);
    }

    [Fact]
    public async Task ValidateAsync_PasswordAtMaxLength_PassesAndOneOverFails()
    {
        Assert.True((await _validator.ValidateAsync(
            new SignInCommand("admin", new string('p', AuthConstants.MaxPasswordLength)))).IsValid);

        var error = Assert.Single((await _validator.ValidateAsync(
            new SignInCommand("admin", new string('p', AuthConstants.MaxPasswordLength + 1)))).Errors);
        Assert.Equal(nameof(SignInCommand.Password), error.PropertyName);
    }

    [Fact]
    public async Task ValidateAsync_RejectedPassword_NeverAppearsInTheExceptionText()
    {
        // LoggingBehavior writes exception.ToString() to app_logs, and the 400 reply carries the messages.
        var password = "S3cret-" + new string('x', AuthConstants.MaxPasswordLength);
        var result = await _validator.ValidateAsync(new SignInCommand("admin", password));

        Assert.False(result.IsValid);
        Assert.DoesNotContain(password, new ValidationException(result.Errors).ToString());
        Assert.All(result.Errors, e => Assert.DoesNotContain(password, e.ErrorMessage));
    }

    [Fact]
    public void ToString_AnyCommand_LeavesOutThePassword()
    {
        Assert.DoesNotContain("S3cret", new SignInCommand("admin", "S3cret").ToString());
    }
}
