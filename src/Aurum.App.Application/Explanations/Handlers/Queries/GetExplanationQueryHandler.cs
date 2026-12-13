using Aurum.App.Application.Explanations.Queries;
using Aurum.App.DTOs.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using MediatR;

namespace Aurum.App.Application.Explanations.Handlers.Queries;

public sealed class GetExplanationQueryHandler(IExplanationRepository explanations)
    : IRequestHandler<GetExplanationQuery, ExplanationDto?>
{
    public Task<ExplanationDto?> Handle(GetExplanationQuery request, CancellationToken cancellationToken) =>
        explanations.GetByIdAsync(request.Id, request.IncludeSources, cancellationToken);
}
