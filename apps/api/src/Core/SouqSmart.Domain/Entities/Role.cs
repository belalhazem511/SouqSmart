namespace SouqSmart.Domain.Entities;

/// <summary>System role. Rows are seeded by migration; no API creates or deletes one.</summary>
public sealed class Role
{
    private Role()
    {
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public string Code { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public bool IsSystem { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Role Seed(string code, string nameAr, string nameEn) => new()
    {
        Code = code,
        NameAr = nameAr,
        NameEn = nameEn,
        IsSystem = true,
        CreatedAt = DateTimeOffset.UnixEpoch,
    };
}
