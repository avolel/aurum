using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Validators;
using Aurum.App.DTOs.Users;
using FluentValidation;

namespace Aurum.Api.Tests.Validators;

/// <summary>The profile's own rules are covered by <see cref="SaveOwnProfileCommandValidatorTests"/>.</summary>
public class CompleteSetupCommandValidatorTests
{
    private const string New = "the brand new password";
    private static readonly string Hash = new('a', 64);

    private readonly CompleteSetupCommandValidator _validator = new();

    private static CompleteSetupCommand Command(
        long userId = 1, string? sessionHash = null, string newPassword = New, string firstName = "Alice") =>
        new(userId, sessionHash ?? Hash, newPassword, new UserProfileDto(firstName, "Smith", null, null));

    private async Task<string> SingleErrorPropertyAsync(CompleteSetupCommand command) =>
        Assert.Single((await _validator.ValidateAsync(command)).Errors).PropertyName;

    [Fact]
    public async Task ValidateAsync_WithPasswordAndRequiredNames_Passes()
    {
        Assert.True((await _validator.ValidateAsync(Command())).IsValid);
    }

    [Fact]
    public async Task ValidateAsync_WithOneBadField_FailsOnThatField()
    {
        Assert.Equal(nameof(CompleteSetupCommand.UserId), await SingleErrorPropertyAsync(Command(userId: 0)));
        Assert.Equal(nameof(CompleteSetupCommand.SessionHash), await SingleErrorPropertyAsync(Command(sessionHash: "x")));
        Assert.Equal("Profile.FirstName", await SingleErrorPropertyAsync(Command(firstName: "")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("eleven char")]
    public async Task ValidateAsync_WithEmptyOrShortPassword_FailsWithoutRepeatingIt(string newPassword)
    {
        var error = Assert.Single((await _validator.ValidateAsync(Command(newPassword: newPassword))).Errors);

        Assert.Equal(nameof(CompleteSetupCommand.NewPassword), error.PropertyName);
        Assert.DoesNotContain("eleven char", error.ErrorMessage);
    }

    [Fact]
    public void ToString_AnyCommand_LeavesOutThePassword()
    {
        Assert.DoesNotContain(New, Command().ToString());
    }
}
