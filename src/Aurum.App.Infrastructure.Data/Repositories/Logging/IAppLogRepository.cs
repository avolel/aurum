using Aurum.App.DTOs.Logging;
using Aurum.App.Infrastructure.Data.Entities.Logging;

namespace Aurum.App.Infrastructure.Data.Repositories.Logging;

/// <summary>Writes <c>app_logs</c>. Only the log drain uses it.</summary>
public interface IAppLogRepository
{
    /// <summary>Saved by the caller's unit of work.</summary>
    void AddRange(IEnumerable<NewAppLog> logs);
}

/// <inheritdoc />
public sealed class AppLogRepository(AurumDbContext db) : IAppLogRepository
{
    public void AddRange(IEnumerable<NewAppLog> logs) =>
        db.AppLogs.AddRange(logs.Select(l => new AppLog
        {
            LogType = l.LogType,
            Level = l.Level,
            Action = l.Action,
            Details = l.Details,
            StatusCode = l.StatusCode,
            ExceptionType = l.ExceptionType,
            StackTrace = l.StackTrace,
            DurationMs = l.DurationMs,
            UserId = l.UserId,
            TenantId = l.TenantId,
            IpAddress = l.IpAddress,
            UserAgent = l.UserAgent,
            RequestPath = l.RequestPath,
            HttpMethod = l.HttpMethod,
            CorrelationId = l.CorrelationId,
            Source = l.Source,
            // The save's audit stamp overwrites these with the save time today.
            CreatedAt = l.LoggedAt,
            UpdatedAt = l.LoggedAt,
        }));
}
