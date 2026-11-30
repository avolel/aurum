using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Validators;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.Api.Tests.Validators;

public class ChangeOwnPasswordCommandValidatorTests
{
    private const string Current = "old";
    private const string New = "the brand new password";
    private static readonly string Hash = new('a', 64);

    private readonly ChangeOwnPasswordCommandValidator _validator = new();

    private static ChangeOwnPasswordCommand Command(
        long userId = 1, string? sessionHash = null, string current = Current, string newPassword = New) =>
        new(userId, sessionHash ?? Hash, current, newPassword);

    private async Task<string> SingleErrorPropertyAsync(ChangeOwnPasswordCommand command) =>
        Assert.Single((await _validator.ValidateAsync(command)).Errors).PropertyName;

    [Fact]
    public async Task ValidateAsync_WithShortCurrentPassword_Passes()
    {
        // The current password may predate the length rule; only the new one is held to it.
        Assert.True((await _validator.ValidateAsync(Command())).IsValid);
    }

    [Fact]
    public async Task ValidateAsync_WithNonPositiveUserId_Fails()
    {
        Assert.Equal(nameof(ChangeOwnPasswordCommand.UserId), await SingleErrorPropertyAsync(Command(userId: 0)));
    }

    [Fact]
    public async Task ValidateAsync_WithMalformedSessionHash_Fails()
    {
        Assert.Equal(nameof(ChangeOwnPasswordCommand.SessionHash), await SingleErrorPropertyAsync(Command(sessionHash: "x")));
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyCurrentPassword_Fails()
    {
        Assert.Equal(nameof(ChangeOwnPasswordCommand.CurrentPassword), await SingleErrorPropertyAsync(Command(current: "")));
    }

    [Fact]
    public async Task ValidateAsync_CurrentPasswordAtMaxLength_PassesAndOneOverFails()
    {
        Assert.True((await _validator.ValidateAsync(Command(current: new string('p', AuthConstants.MaxPasswordLength)))).IsValid);

        Assert.Equal(nameof(ChangeOwnPasswordCommand.CurrentPassword),
            await SingleErrorPropertyAsync(Command(current: new string('p', AuthConstants.MaxPasswordLength + 1))));
    }

    [Theory]
    [InlineData("")]
    [InlineData("eleven char")]
    public async Task ValidateAsync_WithEmptyOrShortNewPassword_Fails(string newPassword)
    {
        Assert.Equal(nameof(ChangeOwnPasswordCommand.NewPassword), await SingleErrorPropertyAsync(Command(newPassword: newPassword)));
    }

    [Fact]
    public async Task ValidateAsync_NewPasswordAtMaxLength_PassesAndOneOverFails()
    {
        Assert.True((await _validator.ValidateAsync(Command(newPassword: new string('p', AuthConstants.MaxPasswordLength)))).IsValid);

        Assert.Equal(nameof(ChangeOwnPasswordCommand.NewPassword),
            await SingleErrorPropertyAsync(Command(newPassword: new string('p', AuthConstants.MaxPasswordLength + 1))));
    }

    [Fact]
    public async Task ValidateAsync_RejectedPasswords_NeverAppearInTheExceptionText()
    {
        var result = await _validator.ValidateAsync(Command(current: "", newPassword: "S3cr-short"));

        Assert.Equal(2, result.Errors.Count);
        Assert.DoesNotContain("S3cr-short", new ValidationException(result.Errors).ToString());
    }

    [Fact]
    public void ToString_AnyCommand_LeavesOutBothPasswords()
    {
        var text = Command(current: "S3cret-current").ToString();

        Assert.DoesNotContain("S3cret-current", text);
        Assert.DoesNotContain(New, text);
    }
}
