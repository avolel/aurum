namespace Aurum.App.Application.Users.DTOs;

public sealed record UserDto(long Id, string UserName, string Role, string Status, DateTimeOffset CreatedAt);
