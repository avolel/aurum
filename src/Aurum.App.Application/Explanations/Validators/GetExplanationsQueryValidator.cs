using Aurum.App.Application.Explanations.Queries;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using FluentValidation;

namespace Aurum.App.Application.Explanations.Validators;

public sealed class GetExplanationsQueryValidator : AbstractValidator<GetExplanationsQuery>
{
    public GetExplanationsQueryValidator()
    {
        RuleFor(q => q.Symbol)
            .Must(s => SupportedSymbol.Find(s) is not null)
            .WithMessage($"Symbol must be one of: {string.Join(", ", SupportedSymbol.All)}.");

        // Exact match: the column is compared as stored, so "published" would match nothing.
        RuleFor(q => q.Status)
            .Must(status => ExplanationStatus.All.Contains(status))
            .When(q => q.Status is not null)
            .WithMessage($"'status' must be one of: {string.Join(", ", ExplanationStatus.All)}.");

        RuleFor(q => q.Cursor)
            .Must(cursor => Cursor.TryDecode(cursor!, out _))
            .When(q => q.Cursor is not null)
            .WithMessage("'cursor' is not one this server issued. Pass a page's nextCursor unchanged.");
    }
}
