namespace Aurum.App.DTOs.Quota;

/// <summary>A stored period's count, limit and whether the provider has refused it (D-7).</summary>
public sealed record QuotaWindowDto(
    int RequestsUsed,
    int RequestLimit,
    DateTimeOffset PeriodEndsAt,
    bool ProviderRejected);
