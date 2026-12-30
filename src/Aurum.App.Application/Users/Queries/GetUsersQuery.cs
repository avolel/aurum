using Aurum.App.Application.Common.CQRS;
using Aurum.App.DTOs.Users;

namespace Aurum.App.Application.Users.Queries;

/// <summary>Every user, oldest first. For the Admin's user screen.</summary>
/// <remarks>
/// No validator: there is no input. Not paged: the app has a handful of accounts, and the screen
/// shows them all.
/// </remarks>
public sealed record GetUsersQuery : IQuery<IReadOnlyList<UserDto>>;
