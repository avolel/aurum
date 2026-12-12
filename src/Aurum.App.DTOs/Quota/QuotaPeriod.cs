namespace Aurum.App.DTOs.Quota;

/// <summary>A source's current accounting period and its budget (D-9). One <c>api_quota_windows</c> row.</summary>
public sealed record QuotaPeriod(
    string SourceCode,
    string PeriodKey,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int RequestLimit);
