namespace Aurum.App.Infrastructure.Auth.Passwords;

public interface IPasswordService
{
    /// <summary>A salted hash for <c>users.PasswordHash</c>. Two calls with one password give different hashes.</summary>
    string Hash(string password);

    /// <summary>True if <paramref name="password"/> matches <paramref name="hash"/>.</summary>
    bool Verify(string hash, string password);
}
