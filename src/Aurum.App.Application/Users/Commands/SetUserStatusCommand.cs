using Aurum.App.Application.Common.CQRS;
using Aurum.App.Application.Users.DTOs;

namespace Aurum.App.Application.Users.Commands;

/// <summary>
/// An Admin locks, unlocks or deactivates a user. Any status but Active ends every session of that user.
/// </summary>
/// <param name="Status">A <c>UserStatuses</c> value.</param>
/// <remarks>Admin-only is enforced by the endpoint's policy, not here.</remarks>
public sealed record SetUserStatusCommand(long UserId, string Status) : ICommand<UserCommandOutcome>;
