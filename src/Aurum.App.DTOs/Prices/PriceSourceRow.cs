namespace Aurum.App.DTOs.Prices;

/// <summary>
/// One <c>price_sources</c> row. The sources query adds settings, the circuit and the quota to it
/// to build <see cref="PriceSourceStatusDto"/>.
/// </summary>
public sealed record PriceSourceRow(
    string Code,
    string DisplayName,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset? LastFailureAt,
    string? LastFailureReason);
