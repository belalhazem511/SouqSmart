namespace SouqSmart.Domain.Entities;

/// <summary>
/// Append-only audit row. Written in the same transaction as the change it records;
/// no field is ever updated (OD-22 retention policy still open).
/// </summary>
public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid? ActorUserId { get; private set; }

    public string? ActorRole { get; private set; }

    public string Action { get; private set; } = null!;

    public string EntityType { get; private set; } = null!;

    public string? EntityId { get; private set; }

    public string? IpHash { get; private set; }

    public string? UserAgent { get; private set; }

    public string? Data { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static AuditLog Record(
        string action,
        string entityType,
        string? entityId,
        DateTimeOffset now,
        Guid? actorUserId = null,
        string? actorRole = null,
        string? ipHash = null,
        string? userAgent = null,
        string? data = null) => new()
    {
        Action = action,
        EntityType = entityType,
        EntityId = entityId,
        ActorUserId = actorUserId,
        ActorRole = actorRole,
        IpHash = ipHash,
        UserAgent = Truncate(userAgent, 500),
        Data = data,
        CreatedAt = now,
    };

    private static string? Truncate(string? value, int length) =>
        value is null || value.Length <= length ? value : value[..length];
}
