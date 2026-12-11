namespace SouqSmart.Domain.Entities;

public sealed class UserRole
{
    private UserRole()
    {
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid UserId { get; private set; }

    public Guid RoleId { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public Guid? AssignedBy { get; private set; }

    public Role Role { get; private set; } = null!;

    public static UserRole Assign(Guid userId, Guid roleId, DateTimeOffset now, Guid? assignedBy = null) => new()
    {
        UserId = userId,
        RoleId = roleId,
        AssignedAt = now,
        AssignedBy = assignedBy,
    };
}
