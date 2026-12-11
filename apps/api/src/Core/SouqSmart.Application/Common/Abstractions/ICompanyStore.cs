using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>Offset paging and the closed filter set of `GET /companies`.</summary>
public sealed record CompanyListFilter(
    string? Query,
    Guid? CompanyTypeId,
    bool VerifiedOnly,
    string Sort,
    int PageIndex,
    int PageSize);

/// <summary>Admin listing: every status is visible, so archived rows are included.</summary>
public sealed record AdminCompanyFilter(
    IReadOnlyCollection<string> Statuses,
    Guid? CompanyTypeId,
    string? Query,
    bool AwaitingReview,
    string Sort,
    int PageIndex,
    int PageSize);

/// <summary>
/// Persistence port for the company cluster. Every vendor method takes the company id the
/// transport already validated, so the store never resolves "the caller's company" itself.
/// </summary>
public interface ICompanyStore
{
    Task<Company?> FindByIdAsync(Guid companyId, CancellationToken cancellationToken);

    /// <summary>Public read by id **or** slug; only an approved company is returned.</summary>
    Task<Company?> FindPublicAsync(string idOrSlug, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Company> Items, int TotalCount)> ListPublicAsync(
        CompanyListFilter filter,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<Company> Items, int TotalCount)> ListForAdminAsync(
        AdminCompanyFilter filter,
        CancellationToken cancellationToken);

    Task AddCompanyAsync(Company company, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyType>> ListCompanyTypesAsync(CancellationToken cancellationToken);

    Task<CompanyType?> FindCompanyTypeAsync(Guid companyTypeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyMembership>> ListActiveMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken);

    /// <summary>An active membership of this user in this company, or null. Re-checked per request.</summary>
    Task<CompanyMembership?> FindActiveMembershipAsync(
        Guid userId,
        Guid companyId,
        CancellationToken cancellationToken);

    Task AddMembershipAsync(CompanyMembership membership, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyMembership>> ListMembershipsOfCompanyAsync(
        Guid companyId,
        CancellationToken cancellationToken);

    /// <summary>True when the user already owns an active membership somewhere (INV-04).</summary>
    Task<bool> UserOwnsCompanyAsync(Guid userId, CancellationToken cancellationToken);

    Task<int> CountActiveOwnersAsync(Guid companyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyDocument>> ListDocumentsAsync(Guid companyId, CancellationToken cancellationToken);

    Task AddDocumentAsync(CompanyDocument document, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyBadge>> ListBadgesAsync(
        IReadOnlyCollection<Guid> companyIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ServiceArea>> ListServiceAreasAsync(Guid companyId, CancellationToken cancellationToken);

    Task<CompanyApprovalReview?> FindOpenReviewAsync(Guid companyId, CancellationToken cancellationToken);

    Task<int> CountReviewsAsync(Guid companyId, CancellationToken cancellationToken);

    Task AddReviewAsync(CompanyApprovalReview review, CancellationToken cancellationToken);

    void AddAudit(AuditLog entry);

    void AddNotification(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
