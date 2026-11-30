using Aurum.App.Application.Sessions.Commands;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.App.Application.Sessions.Validators;

/// <remarks>
/// Fixed messages only: a <c>{PropertyValue}</c> would copy the password into the 400 reply and into
/// <c>app_logs</c> through the logged <c>ValidationException</c>.
/// </remarks>
public sealed class SignInCommandValidator : AbstractValidator<SignInCommand>
{
    public SignInCommandValidator()
    {
        RuleFor(c => c.UserName)
            .NotEmpty().WithMessage("'userName' is required.")
            .MaximumLength(UserConstants.MaxUserNameLength)
            .WithMessage($"'userName' must be {UserConstants.MaxUserNameLength} characters or fewer.");

        RuleFor(c => c.Password)
            .NotEmpty().WithMessage("'password' is required.")
            .MaximumLength(AuthConstants.MaxPasswordLength)
            .WithMessage($"'password' must be {AuthConstants.MaxPasswordLength} characters or fewer.");
    }
}
