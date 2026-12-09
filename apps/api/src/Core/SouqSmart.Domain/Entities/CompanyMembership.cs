using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// Links a login identity to a company. This is the **only** source of a vendor's company id:
/// a client-supplied id is never trusted (INV-03). One membership per user and company, and at
/// most one active Owner per company (INV-04).
/// </summary>
public sealed class CompanyMembership : AuditableEntity
{
    /// <summary>Membership roles that may change the company profile.</summary>
    public static readonly IReadOnlyCollection<CompanyMembershipRole> Writers =
        [CompanyMembershipRole.Owner, CompanyMembershipRole.Manager];

    private CompanyMembership()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid UserAccountId { get; private set; }

    public CompanyMembershipRole Role { get; private set; } = CompanyMembershipRole.Staff;

    public CompanyMembershipStatus Status { get; private set; } = CompanyMembershipStatus.Active;

    public Guid? InvitedBy { get; private set; }

    public DateTimeOffset? InvitedAt { get; private set; }

    public DateTimeOffset? JoinedAt { get; private set; }

    public Company Company { get; private set; } = null!;

    public static CompanyMembership Owner(Guid companyId, Guid userId, DateTimeOffset now) => new()
    {
        CompanyId = companyId,
        UserAccountId = userId,
        Role = CompanyMembershipRole.Owner,
        Status = CompanyMembershipStatus.Active,
        JoinedAt = now,
        CreatedAt = now,
    };

    public bool IsActive => Status == CompanyMembershipStatus.Active;

    public bool CanWriteProfile => IsActive && Writers.Contains(Role);

    public bool IsOwner => IsActive && Role == CompanyMembershipRole.Owner;

    public void EnsureOwner()
    {
        if (!IsOwner)
        {
            throw new ForbiddenException();
        }
    }
}
