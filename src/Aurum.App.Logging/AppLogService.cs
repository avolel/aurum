using Aurum.App.DTOs.Logging;
using Aurum.App.SharedKernel.Constants;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace Aurum.App.Logging;

/// <inheritdoc />
public sealed class AppLogService<T>(
    IAppLogQueue queue,
    IRequestContextAccessor context,
    TimeProvider clock) : IAppLogService<T>
{
    public Task LogAsync(
        LogType logType,
        string action,
        string? details = null,
        int? statusCode = null,
        long? durationMs = null,
        LogLevel level = LogLevel.Information,
        CancellationToken ct = default)
    {
        queue.TryEnqueue(Entry(logType, level, action) with
        {
            Details = Truncate(details, AppLogColumnLengths.MaxDetailsLength),
            StatusCode = statusCode,
            DurationMs = durationMs,
        });

        return Task.CompletedTask;
    }

    public Task LogErrorAsync(
        string action,
        Exception exception,
        int statusCode = 500,
        string? details = null,
        LogType logType = LogType.ActionLog,
        CancellationToken ct = default)
    {
        // ToString(), not Message, to keep inner exceptions (where the SQLSTATE lives).
        // The caller's details go first so the cut to the column length never drops them.
        var text = details is null ? exception.ToString() : $"{details}\n{exception}";

        queue.TryEnqueue(Entry(logType, LogLevel.Error, action) with
        {
            Details = Truncate(text, AppLogColumnLengths.MaxDetailsLength),
            ExceptionType = Truncate(exception.GetType().FullName, AppLogColumnLengths.MaxExceptionTypeLength),
            StackTrace = Truncate(exception.StackTrace, AppLogColumnLengths.MaxStackTraceLength),
            StatusCode = statusCode,
        });

        return Task.CompletedTask;
    }

    /// <summary>The fields every row has: its kind, the request it came from, and the time.</summary>
    private NewAppLog Entry(LogType logType, LogLevel level, string action)
    {
        var current = context.Current;

        return new NewAppLog(
            logType.ToString(),
            level.ToString(),
            Truncate(action, AppLogColumnLengths.MaxActionLength),
            // Stamped now, not at save: the drain writes it later.
            LoggedAt: clock.GetUtcNow(),
            Source: Truncate(typeof(T).Name, AppLogColumnLengths.MaxSourceLength),
            UserId: Truncate(current.UserId, AppLogColumnLengths.MaxUserIdLength),
            TenantId: Truncate(current.TenantId, AppLogColumnLengths.MaxTenantIdLength),
            IpAddress: Truncate(current.IpAddress, AppLogColumnLengths.MaxIpAddressLength),
            UserAgent: Truncate(current.UserAgent, AppLogColumnLengths.MaxUserAgentLength),
            RequestPath: Truncate(current.RequestPath, AppLogColumnLengths.MaxRequestPathLength),
            HttpMethod: Truncate(current.HttpMethod, AppLogColumnLengths.MaxHttpMethodLength),
            CorrelationId: Truncate(current.CorrelationId, AppLogColumnLengths.MaxCorrelationIdLength));
    }

    [return: NotNullIfNotNull(nameof(value))]
    private static string? Truncate(string? value, int max) =>
        value is null || value.Length <= max ? value : value[..max];
}
