namespace Aurum.App.DTOs.Users;

/// <param name="Profile">Null until the user fills it in.</param>
public sealed record UserDto(
    long Id,
    string UserName,
    string Role,
    string Status,
    DateTimeOffset CreatedAt,
    bool MustChangePassword,
    UserProfileDto? Profile);
