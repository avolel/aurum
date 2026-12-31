namespace Aurum.App.DTOs.Users;

/// <summary>A new account. It starts Active. <c>UserName</c> is stored as given, so trim it first.</summary>
/// <param name="MustChangePassword">True when someone else chose the password.</param>
public sealed record NewUser(string UserName, string PasswordHash, string Role, bool MustChangePassword);
