namespace Aurum.App.DTOs.Users;

/// <summary>A new account. It starts Active. <c>UserName</c> is stored as given, so trim it first.</summary>
public sealed record NewUser(string UserName, string PasswordHash, string Role);
