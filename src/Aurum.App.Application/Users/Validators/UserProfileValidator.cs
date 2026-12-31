using Aurum.App.DTOs.Users;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

/// <remarks>
/// Fixed messages only: they are written to <c>app_logs</c>, so they never repeat what was typed.
/// Values are checked trimmed, because that is how the repository stores them.
/// </remarks>
public sealed class UserProfileValidator : AbstractValidator<UserProfileDto>
{
    public UserProfileValidator()
    {
        RuleFor(p => p.FirstName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("'firstName' is required.")
            .Must(name => name.Trim().Length <= UserConstants.MaxProfileNameLength)
            .WithMessage($"'firstName' must be {UserConstants.MaxProfileNameLength} characters or fewer.");

        RuleFor(p => p.LastName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("'lastName' is required.")
            .Must(name => name.Trim().Length <= UserConstants.MaxProfileNameLength)
            .WithMessage($"'lastName' must be {UserConstants.MaxProfileNameLength} characters or fewer.");

        RuleFor(p => p.DisplayName)
            .Must(name => name is null || name.Trim().Length <= UserConstants.MaxProfileNameLength)
            .WithMessage($"'displayName' must be {UserConstants.MaxProfileNameLength} characters or fewer.");

        // EmailAddress only checks for one @ with something on each side; the address is not verified.
        RuleFor(p => p.Email!.Trim())
            .Cascade(CascadeMode.Stop)
            .MaximumLength(UserConstants.MaxEmailLength)
            .WithMessage($"'email' must be {UserConstants.MaxEmailLength} characters or fewer.")
            .EmailAddress().WithMessage("'email' is not an email address.")
            .When(p => !string.IsNullOrWhiteSpace(p.Email))
            .OverridePropertyName(nameof(UserProfileDto.Email));
    }
}
