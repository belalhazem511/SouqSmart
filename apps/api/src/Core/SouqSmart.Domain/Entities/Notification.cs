namespace SouqSmart.Domain.Entities;

/// <summary>In-app notification. Both locales are stored; the client picks one.</summary>
public sealed class Notification : AuditableEntity
{
    private Notification()
    {
    }

    public Guid UserId { get; private set; }

    public string Type { get; private set; } = null!;

    public string TitleAr { get; private set; } = null!;

    public string TitleEn { get; private set; } = null!;

    public string BodyAr { get; private set; } = null!;

    public string BodyEn { get; private set; } = null!;

    public string? Link { get; private set; }

    public bool IsRead { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public static Notification Create(
        Guid userId,
        string type,
        string titleAr,
        string titleEn,
        string bodyAr,
        string bodyEn,
        DateTimeOffset now,
        string? link = null) => new()
    {
        UserId = userId,
        Type = type,
        TitleAr = titleAr,
        TitleEn = titleEn,
        BodyAr = bodyAr,
        BodyEn = bodyEn,
        Link = string.IsNullOrWhiteSpace(link) ? null : link,
        CreatedAt = now,
    };

    public void MarkRead(DateTimeOffset now)
    {
        if (IsRead)
        {
            return;
        }

        IsRead = true;
        ReadAt = now;
        MarkUpdated(now);
    }
}
