using Aurum.App.Application.Sessions.Commands;
using Aurum.App.Application.Sessions.Validators;

namespace Aurum.Api.Tests.Validators;

public class SignOutCommandValidatorTests
{
    private static readonly string Hash = new('a', 64);

    private readonly SignOutCommandValidator _validator = new();

    [Fact]
    public async Task ValidateAsync_WithIdAndHash_Passes()
    {
        Assert.True((await _validator.ValidateAsync(new SignOutCommand(1, Hash))).IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ValidateAsync_WithNonPositiveUserId_Fails(long userId)
    {
        var error = Assert.Single((await _validator.ValidateAsync(new SignOutCommand(userId, Hash))).Errors);
        Assert.Equal(nameof(SignOutCommand.UserId), error.PropertyName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    public async Task ValidateAsync_WithMalformedHash_Fails(string sessionHash)
    {
        var error = Assert.Single((await _validator.ValidateAsync(new SignOutCommand(1, sessionHash))).Errors);
        Assert.Equal(nameof(SignOutCommand.SessionHash), error.PropertyName);
    }

    [Fact]
    public async Task ValidateAsync_HashLengthExactPassesAndOneOverFails()
    {
        Assert.True((await _validator.ValidateAsync(new SignOutCommand(1, new string('0', 64)))).IsValid);
        Assert.False((await _validator.ValidateAsync(new SignOutCommand(1, new string('0', 65)))).IsValid);
    }

    [Fact]
    public async Task ValidateAsync_UppercaseHex_Fails()
    {
        // The store writes lowercase; an uppercase hash would name a key that never exists.
        Assert.False((await _validator.ValidateAsync(new SignOutCommand(1, new string('A', 64)))).IsValid);
    }
}
