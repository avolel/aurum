using Aurum.App.Infrastructure.Data.Entities.Users;
using Microsoft.AspNetCore.Identity;

namespace Aurum.App.Infrastructure.Auth.Passwords;

/// <summary>ASP.NET's PBKDF2 hasher: a random salt per hash, with the salt and settings stored in the hash.</summary>
internal sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> _hasher = new();

    // The default hasher never reads the user, so null is safe.
    public string Hash(string password) => _hasher.HashPassword(null!, password);

    // SuccessRehashNeeded counts as a match: the hash is older settings, the password is right.
    public bool Verify(string hash, string password) =>
        _hasher.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
}
