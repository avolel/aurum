using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

internal static class PasswordRules
{
    /// <summary>
    /// The rule for every password a user sets. Fixed messages only: a <c>{PropertyValue}</c> would copy
    /// the password into the 400 reply and, through the logged exception, into <c>app_logs</c>.
    /// </summary>
    public static IRuleBuilderOptions<T, string> NewPassword<T>(this IRuleBuilderInitial<T, string> rule, string fieldName) =>
        // Stop at the first failure, so an empty password is "required", not also "too short".
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage($"'{fieldName}' is required.")
            .MinimumLength(AuthConstants.MinPasswordLength)
            .WithMessage($"'{fieldName}' must be at least {AuthConstants.MinPasswordLength} characters.")
            .MaximumLength(AuthConstants.MaxPasswordLength)
            .WithMessage($"'{fieldName}' must be {AuthConstants.MaxPasswordLength} characters or fewer.");
}
