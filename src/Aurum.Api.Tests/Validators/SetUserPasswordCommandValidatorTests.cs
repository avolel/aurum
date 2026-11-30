using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Validators;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Validators;

public class SetUserPasswordCommandValidatorTests
{
    private const string New = "the brand new password";

    private readonly SetUserPasswordCommandValidator _validator = new();

    private async Task<string> SingleErrorPropertyAsync(SetUserPasswordCommand command) =>
        Assert.Single((await _validator.ValidateAsync(command)).Errors).PropertyName;

    [Fact]
    public async Task ValidateAsync_WithValidInput_Passes()
    {
        Assert.True((await _validator.ValidateAsync(new SetUserPasswordCommand(1, New))).IsValid);
    }

    [Fact]
    public async Task ValidateAsync_WithNonPositiveUserId_Fails()
    {
        Assert.Equal(nameof(SetUserPasswordCommand.UserId), await SingleErrorPropertyAsync(new SetUserPasswordCommand(0, New)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("eleven char")]
    public async Task ValidateAsync_WithEmptyOrShortPassword_Fails(string password)
    {
        Assert.Equal(nameof(SetUserPasswordCommand.NewPassword), await SingleErrorPropertyAsync(new SetUserPasswordCommand(1, password)));
    }

    [Fact]
    public async Task ValidateAsync_PasswordAtMaxLength_PassesAndOneOverFails()
    {
        Assert.True((await _validator.ValidateAsync(
            new SetUserPasswordCommand(1, new string('p', AuthConstants.MaxPasswordLength)))).IsValid);

        Assert.Equal(nameof(SetUserPasswordCommand.NewPassword), await SingleErrorPropertyAsync(
            new SetUserPasswordCommand(1, new string('p', AuthConstants.MaxPasswordLength + 1))));
    }

    [Fact]
    public void ToString_AnyCommand_LeavesOutThePassword()
    {
        Assert.DoesNotContain(New, new SetUserPasswordCommand(1, New).ToString());
    }
}
