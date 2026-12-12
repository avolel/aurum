namespace Aurum.App.DTOs.Logging;

/// <summary>An <c>app_logs</c> row to store. Every text is already cut to its column's length.</summary>
/// <param name="LoggedAt">When the log call ran, not when the drain saves it.</param>
/// <param name="Source">The <c>T</c> of <c>IAppLogService&lt;T&gt;</c>.</param>
public sealed record NewAppLog(
    string LogType,
    string Level,
    string Action,
    DateTimeOffset LoggedAt,
    string? Details = null,
    int? StatusCode = null,
    string? ExceptionType = null,
    string? StackTrace = null,
    long? DurationMs = null,
    string? UserId = null,
    string? TenantId = null,
    string? IpAddress = null,
    string? UserAgent = null,
    string? RequestPath = null,
    string? HttpMethod = null,
    string? CorrelationId = null,
    string? Source = null);
