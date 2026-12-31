using Aurum.App.Application.Common.CQRS;
using Aurum.App.DTOs.Users;

namespace Aurum.App.Application.Users.Commands;

/// <summary>The signed-in user creates or replaces their own profile.</summary>
/// <param name="UserId">From the request's claims, never the body.</param>
public sealed record SaveOwnProfileCommand(long UserId, UserProfileDto Profile) : ICommand<UserCommandOutcome>;
