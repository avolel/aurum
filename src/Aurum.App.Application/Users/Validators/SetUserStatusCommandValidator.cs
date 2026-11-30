using Aurum.App.Application.Users.Commands;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

public sealed class SetUserStatusCommandValidator : AbstractValidator<SetUserStatusCommand>
{
    private static readonly string[] Statuses = [UserStatuses.Active, UserStatuses.Locked, UserStatuses.Deactivated];

    public SetUserStatusCommandValidator()
    {
        RuleFor(c => c.UserId).GreaterThan(0).WithMessage("'id' must be a positive id.");

        // Exact match: the value is stored as written, and sign-in compares it exactly.
        RuleFor(c => c.Status)
            .Must(status => Statuses.Contains(status))
            .WithMessage($"'status' must be one of: {string.Join(", ", Statuses)}.");
    }
}
