using Aurum.App.Application.Users.Commands;
using FluentValidation;

namespace Aurum.App.Application.Users.Validators;

public sealed class SetUserPasswordCommandValidator : AbstractValidator<SetUserPasswordCommand>
{
    public SetUserPasswordCommandValidator()
    {
        RuleFor(c => c.UserId).GreaterThan(0).WithMessage("'id' must be a positive id.");
        RuleFor(c => c.NewPassword).NewPassword("newPassword");
    }
}
