using Aurum.App.Application.Users.Commands;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

/// <remarks>Fixed messages only, so neither password can reach the reply or the logs.</remarks>
public sealed class ChangeOwnPasswordCommandValidator : AbstractValidator<ChangeOwnPasswordCommand>
{
    public ChangeOwnPasswordCommandValidator()
    {
        RuleFor(c => c.UserId).GreaterThan(0).WithMessage("'userId' must be a positive id.");

        // A SHA-256 hash as lowercase hex, the form RedisSessionStore writes.
        RuleFor(c => c.SessionHash)
            .Matches("^[0-9a-f]{64}$").WithMessage("'sessionHash' is not a session this server issued.");

        // Not held to the new-password rule: an older, shorter password must still be able to change.
        RuleFor(c => c.CurrentPassword)
            .NotEmpty().WithMessage("'currentPassword' is required.")
            .MaximumLength(AuthConstants.MaxPasswordLength)
            .WithMessage($"'currentPassword' must be {AuthConstants.MaxPasswordLength} characters or fewer.");

        RuleFor(c => c.NewPassword).NewPassword("newPassword");
    }
}
