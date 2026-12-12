using Aurum.App.DTOs.Prices;
using Aurum.App.Application.Prices.Queries;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.SharedKernel.Common;
using Aurum.App.SharedKernel.Constants;
using MediatR;

namespace Aurum.App.Application.Prices.Handlers.Queries;

/// <summary>
/// One page of stored ticks for a symbol, oldest first, paged by a keyset cursor.
/// </summary>
/// <remarks>
/// Contract (pinned by <c>GetPriceHistoryQueryHandlerTests</c>):
/// <list type="bullet">
/// <item>The caller's symbol matches ignoring case, via <see cref="SupportedSymbol.Find"/>, and is
/// then compared exactly in SQL.</item>
/// <item>Rows with <c>From &lt;= ObservedAt &lt; To</c>.
/// Half-open, so two adjacent ranges never return the same tick. <c>To</c> null means
/// <c>clock.GetUtcNow()</c>.</item>
/// <item>Ordered by <c>ObservedAt</c>, then <c>Id</c>. <c>Id</c> breaks ties: two sources can report the
/// same <c>ObservedAt</c>.</item>
/// <item>With a cursor, only rows strictly after it: <c>(ObservedAt, Id) &gt; (cursor.Time, cursor.Id)</c>.</item>
/// <item>Page size is <see cref="PaginationHelper.ClampPageSize"/> of <c>Limit</c>. Read one row more
/// than that to learn whether another page exists, and do not return the extra row.</item>
/// <item><c>NextCursor</c> is the last returned row's <c>(ObservedAt, Id)</c>, encoded with
/// <see cref="Cursor.Encode"/>, or null when no row follows it.</item>
/// <item>The validator has already checked the cursor decodes.</item>
/// </list>
/// The query itself is <see cref="IPriceTickRepository.GetPageAsync"/>.
/// </remarks>
public sealed class GetPriceHistoryQueryHandler(IPriceTickRepository ticks, TimeProvider clock)
    : IRequestHandler<GetPriceHistoryQuery, CursorPage<PriceTickDto>>
{
    public async Task<CursorPage<PriceTickDto>> Handle(GetPriceHistoryQuery request, CancellationToken cancellationToken)
    {
        // The validator has checked the symbol, From and the cursor, so the "!"s cannot fail.
        var symbol = SupportedSymbol.Find(request.Symbol)!;
        var from = request.From!.Value.ToUniversalTime();
        var to = request.To?.ToUniversalTime() ?? clock.GetUtcNow();
        var limit = PaginationHelper.ClampPageSize(request.Limit);

        Cursor? after = request.Cursor is not null && Cursor.TryDecode(request.Cursor, out var decoded) ? decoded : null;

        // One extra row says whether another page exists without a COUNT.
        var rows = await ticks.GetPageAsync(symbol, from, to, after, limit + 1, cancellationToken);

        var page = rows.Take(limit).ToList();
        var nextCursor = rows.Count > limit ? new Cursor(page[^1].Tick.ObservedAt, page[^1].Id).Encode() : null;

        return new CursorPage<PriceTickDto>(page.Select(r => r.Tick).ToList(), nextCursor);
    }
}
