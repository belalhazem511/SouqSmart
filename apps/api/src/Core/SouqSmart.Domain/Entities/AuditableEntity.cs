namespace SouqSmart.Domain.Entities;

/// <summary>
/// Base type for rows that carry the common audit columns. There are no soft-delete
/// or concurrency tokens here: S1 uses explicit status columns and database checks.
/// </summary>
public abstract class AuditableEntity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();

    public DateTimeOffset CreatedAt { get; protected set; }

    public DateTimeOffset? UpdatedAt { get; protected set; }

    protected void MarkUpdated(DateTimeOffset now) => UpdatedAt = now;
}
