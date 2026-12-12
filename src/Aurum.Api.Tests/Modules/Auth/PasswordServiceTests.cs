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
    public void Verify_HashStoredBeforeTheHasherTypeChanged_StillMatches()
    {
        // Made by PasswordHasher<User> before PasswordService moved to PasswordHasher<object> (D-35).
        // Stored hashes must keep working: the type argument is not part of the format.
        const string storedHash = "AQAAAAIAAYagAAAAELjCy6P3p3oarjpREHQd38Mr4EpkK6vJpzvmaxM0/9SbpbKu5ZOclpdv396Kx4sZNg==";

        Assert.True(_passwords.Verify(storedHash, Password));
        Assert.False(_passwords.Verify(storedHash, Password + "!"));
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
