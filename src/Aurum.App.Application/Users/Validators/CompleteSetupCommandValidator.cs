using Aurum.App.Application.Users.Commands;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

/// <remarks>Fixed messages only, so neither the password nor the profile can reach the logs.</remarks>
public sealed class CompleteSetupCommandValidator : AbstractValidator<CompleteSetupCommand>
{
    public CompleteSetupCommandValidator()
    {
        RuleFor(c => c.UserId).GreaterThan(0).WithMessage("'userId' must be a positive id.");

        // A SHA-256 hash as lowercase hex, the form RedisSessionStore writes.
        RuleFor(c => c.SessionHash)
            .Matches("^[0-9a-f]{64}$").WithMessage("'sessionHash' is not a session this server issued.");

        RuleFor(c => c.NewPassword).NewPassword("newPassword");
        RuleFor(c => c.Profile).SetValidator(new UserProfileValidator());
    }
}
