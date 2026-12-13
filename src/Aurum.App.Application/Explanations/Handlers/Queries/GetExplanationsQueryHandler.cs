using Aurum.App.Application.Explanations.Queries;
using Aurum.App.DTOs.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using MediatR;

namespace Aurum.App.Application.Explanations.Handlers.Queries;

/// <summary>One page of explanations, newest first, paged by a keyset cursor.</summary>
/// <remarks>
/// Ordered by the row's <c>CreatedAt</c> (when the move was queued), then <c>Id</c>.
/// <c>FinishedAt</c> can't be used: a Waiting row has none. The cursor is the last returned row's
/// <c>(QueuedAt, Id)</c>; the next page is strictly before it.
/// </remarks>
public sealed class GetExplanationsQueryHandler(IExplanationRepository explanations)
    : IRequestHandler<GetExplanationsQuery, CursorPage<ExplanationListItemDto>>
{
    public async Task<CursorPage<ExplanationListItemDto>> Handle(
        GetExplanationsQuery request, CancellationToken cancellationToken)
    {
        // The validator has checked the symbol and the cursor, so the "!" cannot fail.
        var symbol = SupportedSymbol.Find(request.Symbol)!;
        var limit = PaginationHelper.ClampPageSize(request.Limit);

        Cursor? before = request.Cursor is not null && Cursor.TryDecode(request.Cursor, out var decoded) ? decoded : null;

        // One extra row says whether another page exists without a COUNT.
        var rows = await explanations.GetPageAsync(symbol, request.Status, before, limit + 1, cancellationToken);

        var page = rows.Take(limit).ToList();
        var nextCursor = rows.Count > limit ? new Cursor(page[^1].QueuedAt, page[^1].Id).Encode() : null;

        return new CursorPage<ExplanationListItemDto>(page, nextCursor);
    }
}
