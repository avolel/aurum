using Aurum.App.Application.Explanations.Queries;
using FluentValidation;

namespace Aurum.App.Application.Explanations.Validators;

public sealed class GetExplanationQueryValidator : AbstractValidator<GetExplanationQuery>
{
    public GetExplanationQueryValidator()
    {
        RuleFor(q => q.Id).GreaterThan(0);
    }
}
