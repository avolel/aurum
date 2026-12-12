namespace Aurum.App.DTOs.Users;

public sealed record UserDto(long Id, string UserName, string Role, string Status, DateTimeOffset CreatedAt);
