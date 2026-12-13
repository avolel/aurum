using Aurum.App.Application.Common.CQRS;
using Aurum.App.DTOs.Explanations;

namespace Aurum.App.Application.Explanations.Queries;

/// <summary>One explanation in full. Null if the id matches no row.</summary>
/// <param name="IncludeSources">True only for an Admin, from the caller's role claim (D-29, D-37).</param>
public sealed record GetExplanationQuery(long Id, bool IncludeSources) : IQuery<ExplanationDto?>;
