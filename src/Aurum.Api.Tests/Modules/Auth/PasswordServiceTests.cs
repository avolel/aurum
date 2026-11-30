using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Modules.Auth;

public class PasswordServiceTests
{
    private const string Password = "correct horse battery staple";

    private readonly PasswordService _passwords = new();

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        Assert.True(_passwords.Verify(_passwords.Hash(Password), Password));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        Assert.False(_passwords.Verify(_passwords.Hash(Password), Password + "!"));
    }

    [Fact]
    public void Hash_SamePasswordTwice_GivesDifferentHashes()
    {
        // A fresh salt each time, so two users with one password don't share a hash.
        Assert.NotEqual(_passwords.Hash(Password), _passwords.Hash(Password));
    }

    [Fact]
    public void Hash_AnyPassword_HidesItAndFitsTheColumn()
    {
        var hash = _passwords.Hash(Password);

        Assert.DoesNotContain(Password, hash);
        Assert.InRange(hash.Length, 1, UserConstants.MaxPasswordHashLength);
    }
}
