namespace Aurum.App.SharedKernel.Entities;

/// <summary>
/// Audit fields required on every persisted entity. <c>AurumDbContext</c>
/// maintains both timestamps in SaveChanges; callers must not set them.
/// </summary>
public abstract class AuditableEntity
{
    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
