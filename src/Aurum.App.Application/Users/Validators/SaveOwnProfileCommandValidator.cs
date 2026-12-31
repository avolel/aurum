using Aurum.App.Application.Users.Commands;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

public sealed class SaveOwnProfileCommandValidator : AbstractValidator<SaveOwnProfileCommand>
{
    public SaveOwnProfileCommandValidator()
    {
        RuleFor(c => c.UserId).GreaterThan(0).WithMessage("'userId' must be a positive id.");
        RuleFor(c => c.Profile).SetValidator(new UserProfileValidator());
    }
}
