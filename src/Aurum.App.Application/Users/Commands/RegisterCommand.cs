using Aurum.App.Application.Common.CQRS;
using Aurum.App.DTOs.Users;

namespace Aurum.App.Application.Users.Commands;

/// <summary>
/// Creates an account. While there are no users, anyone may, and the account is an Admin whatever
/// <paramref name="Role"/> says. After that, only an Admin may.
/// </summary>
/// <param name="Role">A <c>UserRoles</c> value; null means User. Ignored for the first account.</param>
/// <param name="CallerRole">The signed-in caller's role claim, null when anonymous or still in setup. Set by the server, never the body.</param>
public sealed record RegisterCommand(string UserName, string Password, string? Role, string? CallerRole)
    : ICommand<RegisterResult>
{
    // A record prints every property; this keeps the password out of anything that prints the command.
    public override string ToString() =>
        $"{nameof(RegisterCommand)} {{ UserName = {UserName}, Role = {Role}, CallerRole = {CallerRole} }}";
}
