namespace Aurum.App.SharedKernel.Entities;

/// <summary>
/// Audit fields required on every persisted entity. <c>AurumDbContext</c>
/// maintains both timestamps in SaveChanges. Only <c>AppLogRepository</c> sets
/// <c>CreatedAt</c> itself, to keep the time of the log call.
/// </summary>
public abstract class AuditableEntity
{
    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
