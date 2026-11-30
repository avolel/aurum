using Aurum.App.Application.Common.CQRS;
using Aurum.App.Application.Users.DTOs;

namespace Aurum.App.Application.Users.Queries;

/// <summary>The signed-in user. Null if the id matches no user.</summary>
/// <param name="UserId">From the request's claims, never the query string.</param>
public sealed record GetCurrentUserQuery(long UserId) : IQuery<UserDto?>;
