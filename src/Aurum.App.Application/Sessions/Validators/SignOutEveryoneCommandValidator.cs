using Aurum.App.Application.Sessions.Commands;
using FluentValidation;

namespace Aurum.App.Application.Sessions.Validators;

/// <remarks>
/// Both values come from claims the server set, so a failure here means a wiring bug, not user input.
/// </remarks>
public sealed class SignOutEveryoneCommandValidator : AbstractValidator<SignOutEveryoneCommand>
{
    public SignOutEveryoneCommandValidator()
    {
        RuleFor(c => c.UserId)
            .GreaterThan(0).WithMessage("'userId' must be a positive id.");

        // A SHA-256 hash as lowercase hex, the form RedisSessionStore writes.
        RuleFor(c => c.SessionHash)
            .Matches("^[0-9a-f]{64}$").WithMessage("'sessionHash' is not a session this server issued.");
    }
}
