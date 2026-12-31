using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Validators;
using Aurum.App.DTOs.Users;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.Api.Tests.Validators;

/// <summary>Covers <see cref="UserProfileValidator"/> too, through the command that uses it.</summary>
public class SaveOwnProfileCommandValidatorTests
{
    private readonly SaveOwnProfileCommandValidator _validator = new();

    private static SaveOwnProfileCommand Command(
        long userId = 1, string firstName = "Alice", string lastName = "Smith", string? displayName = null, string? email = null) =>
        new(userId, new UserProfileDto(firstName, lastName, displayName, email));

    private async Task<bool> IsValidAsync(SaveOwnProfileCommand command) =>
        (await _validator.ValidateAsync(command)).IsValid;

    private async Task<string> SingleErrorPropertyAsync(SaveOwnProfileCommand command) =>
        Assert.Single((await _validator.ValidateAsync(command)).Errors).PropertyName;

    [Theory]
    [InlineData(null, null)]
    [InlineData("", " ")]
    [InlineData("Al", " alice@example.com ")]
    public async Task ValidateAsync_WithOrWithoutOptionalFields_Passes(string? displayName, string? email)
    {
        Assert.True(await IsValidAsync(Command(displayName: displayName, email: email)));
    }

    [Fact]
    public async Task ValidateAsync_WithNonPositiveUserId_Fails()
    {
        Assert.Equal(nameof(SaveOwnProfileCommand.UserId), await SingleErrorPropertyAsync(Command(userId: 0)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ValidateAsync_WithBlankRequiredName_Fails(string name)
    {
        Assert.Equal("Profile.FirstName", await SingleErrorPropertyAsync(Command(firstName: name)));
        Assert.Equal("Profile.LastName", await SingleErrorPropertyAsync(Command(lastName: name)));
    }

    [Fact]
    public async Task ValidateAsync_NamesAtMaxLengthOnceTrimmed_PassAndOneOverFails()
    {
        var atMax = " " + new string('a', UserConstants.MaxProfileNameLength) + " ";
        var over = new string('a', UserConstants.MaxProfileNameLength + 1);

        Assert.True(await IsValidAsync(Command(firstName: atMax, lastName: atMax, displayName: atMax)));
        Assert.Equal("Profile.FirstName", await SingleErrorPropertyAsync(Command(firstName: over)));
        Assert.Equal("Profile.LastName", await SingleErrorPropertyAsync(Command(lastName: over)));
        Assert.Equal("Profile.DisplayName", await SingleErrorPropertyAsync(Command(displayName: over)));
    }

    [Fact]
    public async Task ValidateAsync_EmailAtMaxLength_PassesAndOneOverFails()
    {
        const string domain = "@example.com";
        var atMax = new string('a', UserConstants.MaxEmailLength - domain.Length) + domain;

        Assert.True(await IsValidAsync(Command(email: atMax)));
        Assert.Equal("Profile.Email", await SingleErrorPropertyAsync(Command(email: "a" + atMax)));
    }

    [Theory]
    [InlineData("alice")]
    [InlineData("alice@")]
    [InlineData(" @ ")]
    public async Task ValidateAsync_WithMalformedEmail_FailsWithoutRepeatingIt(string email)
    {
        var error = Assert.Single((await _validator.ValidateAsync(Command(email: email))).Errors);

        Assert.Equal("Profile.Email", error.PropertyName);
        Assert.Equal("'email' is not an email address.", error.ErrorMessage);
    }
}
