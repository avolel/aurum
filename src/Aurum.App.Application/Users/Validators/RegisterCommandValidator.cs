using Aurum.App.Application.Users.Commands;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

public sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    private static readonly string[] Roles = [UserRoles.Admin, UserRoles.User];

    public RegisterCommandValidator()
    {
        RuleFor(c => c.UserName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("'userName' is required.")
            // Trimmed, because the handler stores the name trimmed.
            .Must(name => name.Trim().Length <= UserConstants.MaxUserNameLength)
            .WithMessage($"'userName' must be {UserConstants.MaxUserNameLength} characters or fewer.");

        RuleFor(c => c.Password).NewPassword("password");

        // Exact match: the value is stored as written and compared exactly by the Admin policy.
        RuleFor(c => c.Role)
            .Must(role => Roles.Contains(role))
            .When(c => c.Role is not null)
            .WithMessage($"'role' must be one of: {string.Join(", ", Roles)}.");
    }
}
