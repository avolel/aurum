using Aurum.App.Application.Common.CQRS;
using Aurum.App.DTOs.Explanations;
using Aurum.App.SharedKernel.Common;

namespace Aurum.App.Application.Explanations.Queries;

/// <summary>Explanations of one symbol's moves, newest queued first, one page at a time.</summary>
/// <param name="Status">An <c>ExplanationStatus</c> value; null for every status.</param>
/// <param name="Limit">Clamped, not rejected: <see cref="PaginationHelper.ClampPageSize"/>.</param>
/// <param name="Cursor">The previous page's <c>NextCursor</c>; null for the first page.</param>
public sealed record GetExplanationsQuery(
    string Symbol,
    string? Status,
    int? Limit,
    string? Cursor) : IQuery<CursorPage<ExplanationListItemDto>>;
