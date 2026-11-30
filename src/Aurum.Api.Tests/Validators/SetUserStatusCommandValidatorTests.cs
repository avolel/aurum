using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.Validators;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Validators;

public class SetUserStatusCommandValidatorTests
{
    private readonly SetUserStatusCommandValidator _validator = new();

    [Theory]
    [InlineData(UserStatuses.Active)]
    [InlineData(UserStatuses.Locked)]
    [InlineData(UserStatuses.Deactivated)]
    public async Task ValidateAsync_WithEveryStatus_Passes(string status)
    {
        Assert.True((await _validator.ValidateAsync(new SetUserStatusCommand(1, status))).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("locked")]
    [InlineData("Deleted")]
    public async Task ValidateAsync_WithUnknownStatus_Fails(string status)
    {
        // "locked" too: sign-in compares the stored value exactly, so it would never match Locked.
        var error = Assert.Single((await _validator.ValidateAsync(new SetUserStatusCommand(1, status))).Errors);
        Assert.Equal(nameof(SetUserStatusCommand.Status), error.PropertyName);
    }

    [Fact]
    public async Task ValidateAsync_WithNonPositiveUserId_Fails()
    {
        var error = Assert.Single((await _validator.ValidateAsync(new SetUserStatusCommand(0, UserStatuses.Locked))).Errors);
        Assert.Equal(nameof(SetUserStatusCommand.UserId), error.PropertyName);
    }
}
