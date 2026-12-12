using Aurum.App.DTOs.Prices;
using Aurum.App.Application.Prices.Queries;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using MediatR;

namespace Aurum.App.Application.Prices.Handlers.Queries;

/// <summary>
/// One page of saved price-move events, newest first, paged by a keyset cursor.
/// </summary>
/// <remarks>
/// Ordered by <c>DetectedAt</c>, then <c>Id</c>, both descending: one poll saves an event per
/// window that fired, all with the same <c>DetectedAt</c>, so <c>Id</c> is what keeps a page
/// boundary between them from repeating or skipping one. The cursor is the last returned row's
/// <c>(DetectedAt, Id)</c>; the next page is strictly before it.
/// </remarks>
public sealed class GetPriceEventsQueryHandler(IPriceEventRepository events)
    : IRequestHandler<GetPriceEventsQuery, CursorPage<PriceEventDto>>
{
    public async Task<CursorPage<PriceEventDto>> Handle(GetPriceEventsQuery request, CancellationToken cancellationToken)
    {
        // The validator has checked the symbol and the cursor, so the "!" cannot fail.
        var symbol = SupportedSymbol.Find(request.Symbol)!;
        var limit = PaginationHelper.ClampPageSize(request.Limit);

        Cursor? before = request.Cursor is not null && Cursor.TryDecode(request.Cursor, out var decoded) ? decoded : null;

        // MinPercent is the size of the move, so falls count as well as rises.
        // One extra row says whether another page exists without a COUNT.
        var rows = await events.GetPageAsync(
            symbol, request.Window, request.MinPercent, before, limit + 1, cancellationToken);

        var page = rows.Take(limit).ToList();
        var nextCursor = rows.Count > limit ? new Cursor(page[^1].Event.DetectedAt, page[^1].Id).Encode() : null;

        return new CursorPage<PriceEventDto>(page.Select(r => r.Event).ToList(), nextCursor);
    }
}
