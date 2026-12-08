namespace SouqSmart.Domain.Entities;

/// <summary>Profile of an individual or business buyer. One per <see cref="UserAccount"/>.</summary>
public sealed class CustomerProfile : AuditableEntity
{
    private CustomerProfile()
    {
    }

    public Guid UserId { get; private set; }

    public string FullNameAr { get; private set; } = null!;

    public string? FullNameEn { get; private set; }

    public DateOnly? BirthDate { get; private set; }

    public static CustomerProfile Create(Guid userId, string fullNameAr, string? fullNameEn, DateTimeOffset now) => new()
    {
        UserId = userId,
        FullNameAr = fullNameAr.Trim(),
        FullNameEn = string.IsNullOrWhiteSpace(fullNameEn) ? null : fullNameEn.Trim(),
        CreatedAt = now,
    };

    public void Update(string fullNameAr, string? fullNameEn, DateOnly? birthDate, DateTimeOffset now)
    {
        FullNameAr = fullNameAr.Trim();
        FullNameEn = string.IsNullOrWhiteSpace(fullNameEn) ? null : fullNameEn.Trim();
        BirthDate = birthDate;
        MarkUpdated(now);
    }
}
