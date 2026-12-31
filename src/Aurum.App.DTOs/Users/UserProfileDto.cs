namespace Aurum.App.DTOs.Users;

/// <summary>
/// Who the person behind an account is. Also the request body for saving one, so it holds no user id:
/// that comes from the caller's claims.
/// </summary>
public sealed record UserProfileDto(string FirstName, string LastName, string? DisplayName, string? Email);
