using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Application.Sessions.Validators;

namespace Aurum.Api.Tests.Validators;

public class SignOutEveryoneCommandValidatorTests
{
    private static readonly string Hash = new('a', 64);

    private readonly SignOutEveryoneCommandValidator _validator = new();

    [Fact]
    public async Task ValidateAsync_WithIdAndHash_Passes()
    {
        Assert.True((await _validator.ValidateAsync(new SignOutEveryoneCommand(1, Hash))).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ValidateAsync_WithNonPositiveUserId_Fails(long userId)
    {
        var error = Assert.Single((await _validator.ValidateAsync(new SignOutEveryoneCommand(userId, Hash))).Errors);
        Assert.Equal(nameof(SignOutEveryoneCommand.UserId), error.PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task ValidateAsync_WithMalformedHash_Fails(string sessionHash)
    {
        var error = Assert.Single((await _validator.ValidateAsync(new SignOutEveryoneCommand(1, sessionHash))).Errors);
        Assert.Equal(nameof(SignOutEveryoneCommand.SessionHash), error.PropertyName);
    }
}
