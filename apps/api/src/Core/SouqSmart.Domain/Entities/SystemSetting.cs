namespace SouqSmart.Domain.Entities;

/// <summary>Runtime setting. Policy that is not approved yet must live here, not in code.</summary>
public sealed class SystemSetting
{
    private SystemSetting()
    {
    }

    public string Key { get; private set; } = null!;

    public string ValueJson { get; private set; } = null!;

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static SystemSetting Create(string key, string valueJson, DateTimeOffset now, Guid? updatedBy = null) => new()
    {
        Key = key,
        ValueJson = valueJson,
        UpdatedAt = now,
        UpdatedBy = updatedBy,
    };
}
