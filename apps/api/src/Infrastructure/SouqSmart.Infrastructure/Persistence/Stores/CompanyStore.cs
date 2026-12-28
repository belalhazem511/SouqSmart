using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// EF implementation of the company port. Every query is company-scoped where the caller is a
/// vendor, so a foreign row cannot be reached even if a handler passes a wrong id.
/// </summary>
public sealed class CompanyStore(SouqSmartDbContext db, IClock clock) : ICompanyStore
{
    public Task<Company?> FindByIdAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Companies.Include(company => company.CompanyType)
            .FirstOrDefaultAsync(company => company.Id == companyId, cancellationToken);

    public Task<Company?> FindPublicAsync(string idOrSlug, CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        return db.Companies.Include(company => company.CompanyType)
            .FirstOrDefaultAsync(company =>
                company.Status == CompanyStatus.Approved
                && (isId ? company.Id == id : company.Slug == slug),
                cancellationToken);
    }

    public async Task<(IReadOnlyList<Company> Items, int TotalCount)> ListPublicAsync(
        CompanyListFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.Companies.Include(company => company.CompanyType)
            .Where(company => company.Status == CompanyStatus.Approved)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLowerInvariant();

            query = query.Where(company =>
                company.DisplayNameAr.ToLower().Contains(term)
                || company.DisplayNameEn.ToLower().Contains(term));
        }

        if (filter.CompanyTypeId is not null)
        {
            query = query.Where(company => company.CompanyTypeId == filter.CompanyTypeId);
        }

        if (filter.VerifiedOnly)
        {
            query = query.Where(company => company.IsVerified);
        }

        query = filter.Sort switch
        {
            "name" => query.OrderBy(company => company.DisplayNameEn),
            "newest" => query.OrderByDescending(company => company.ApprovedAt),
            "productCount" => query.OrderByDescending(company => company.RatingCount),
            _ => query.OrderByDescending(company => company.RatingAverage)
                .ThenByDescending(company => company.RatingCount),
        };

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<(IReadOnlyList<Company> Items, int TotalCount)> ListForAdminAsync(
        AdminCompanyFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.Companies.Include(company => company.CompanyType).AsNoTracking();

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses
                .Select(value => Enum.Parse<CompanyStatus>(value, true))
                .ToArray();

            query = query.Where(company => statuses.Contains(company.Status));
        }

        if (filter.AwaitingReview)
        {
            query = query.Where(company => company.Status == CompanyStatus.PendingReview);
        }

        if (filter.CompanyTypeId is not null)
        {
            query = query.Where(company => company.CompanyTypeId == filter.CompanyTypeId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLowerInvariant();

            query = query.Where(company =>
                company.DisplayNameAr.ToLower().Contains(term)
                || company.DisplayNameEn.ToLower().Contains(term));
        }

        query = filter.Sort.ToLowerInvariant() switch
        {
            "createdat" => query.OrderByDescending(company => company.CreatedAt),
            "name" => query.OrderBy(company => company.DisplayNameEn),
            "status" => query.OrderBy(company => company.Status),
            _ => query.OrderBy(company => company.SubmittedAt == null).ThenBy(company => company.SubmittedAt),
        };

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task AddCompanyAsync(Company company, CancellationToken cancellationToken)
    {
        db.Companies.Add(company);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<CompanyType>> ListCompanyTypesAsync(CancellationToken cancellationToken) =>
        await db.CompanyTypes.Where(type => type.IsActive).OrderBy(type => type.SortOrder).ToListAsync(cancellationToken);

    public Task<CompanyType?> FindCompanyTypeAsync(Guid companyTypeId, CancellationToken cancellationToken) =>
        db.CompanyTypes.FirstOrDefaultAsync(type => type.Id == companyTypeId, cancellationToken);

    public async Task<IReadOnlyList<CompanyMembership>> ListActiveMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await db.CompanyMemberships
            .Where(membership => membership.UserAccountId == userId
                                 && membership.Status == CompanyMembershipStatus.Active)
            .ToListAsync(cancellationToken);

    public Task<CompanyMembership?> FindActiveMembershipAsync(
        Guid userId,
        Guid companyId,
        CancellationToken cancellationToken) =>
        db.CompanyMemberships.FirstOrDefaultAsync(membership =>
            membership.UserAccountId == userId
            && membership.CompanyId == companyId
            && membership.Status == CompanyMembershipStatus.Active,
            cancellationToken);

    public Task AddMembershipAsync(CompanyMembership membership, CancellationToken cancellationToken)
    {
        db.CompanyMemberships.Add(membership);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<CompanyMembership>> ListMembershipsOfCompanyAsync(
        Guid companyId,
        CancellationToken cancellationToken) =>
        await db.CompanyMemberships
            .Where(membership => membership.CompanyId == companyId)
            .ToListAsync(cancellationToken);

    public Task<bool> UserOwnsCompanyAsync(Guid userId, CancellationToken cancellationToken) =>
        db.CompanyMemberships.AnyAsync(membership =>
            membership.UserAccountId == userId
            && membership.Role == CompanyMembershipRole.Owner
            && membership.Status == CompanyMembershipStatus.Active,
            cancellationToken);

    public Task<int> CountActiveOwnersAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.CompanyMemberships.CountAsync(membership =>
            membership.CompanyId == companyId
            && membership.Role == CompanyMembershipRole.Owner
            && membership.Status == CompanyMembershipStatus.Active,
            cancellationToken);

    public async Task<IReadOnlyList<CompanyDocument>> ListDocumentsAsync(
        Guid companyId,
        CancellationToken cancellationToken) =>
        await db.CompanyDocuments
            .Where(document => document.CompanyId == companyId)
            .OrderByDescending(document => document.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task AddDocumentAsync(CompanyDocument document, CancellationToken cancellationToken)
    {
        db.CompanyDocuments.Add(document);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<CompanyBadge>> ListBadgesAsync(
        IReadOnlyCollection<Guid> companyIds,
        CancellationToken cancellationToken) =>
        await db.CompanyBadges
            .Where(badge => companyIds.Contains(badge.CompanyId)
                            && (badge.ExpiresAt == null || badge.ExpiresAt > clock.UtcNow))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ServiceArea>> ListServiceAreasAsync(
        Guid companyId,
        CancellationToken cancellationToken) =>
        await db.ServiceAreas
            .Where(area => area.CompanyId == companyId)
            .ToListAsync(cancellationToken);

    public Task<CompanyApprovalReview?> FindOpenReviewAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.CompanyApprovalReviews
            .Where(review => review.CompanyId == companyId && review.Status == ApprovalReviewStatus.Pending)
            .OrderByDescending(review => review.Revision)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountReviewsAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.CompanyApprovalReviews.CountAsync(review => review.CompanyId == companyId, cancellationToken);

    public Task AddReviewAsync(CompanyApprovalReview review, CancellationToken cancellationToken)
    {
        db.CompanyApprovalReviews.Add(review);
        return Task.CompletedTask;
    }

    public void AddAudit(AuditLog entry) => db.AuditLogs.Add(entry);

    public void AddNotification(Notification notification) => db.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

/// <summary>EF implementation of the file asset port.</summary>
public sealed class FileAssetStore(SouqSmartDbContext db) : IFileAssetStore
{
    public Task AddAsync(FileAsset asset, CancellationToken cancellationToken)
    {
        db.FileAssets.Add(asset);
        return Task.CompletedTask;
    }

    public Task<FileAsset?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.FileAssets.FirstOrDefaultAsync(asset => asset.Id == id, cancellationToken);

    public Task<FileAsset?> FindOwnedAsync(Guid id, Guid ownerUserId, CancellationToken cancellationToken) =>
        db.FileAssets.FirstOrDefaultAsync(asset => asset.Id == id && asset.OwnerUserId == ownerUserId, cancellationToken);

    /// <summary>
    /// The asset must be a company document **owned by a member of this company**. That is what
    /// stops a vendor attaching another vendor's upload.
    /// </summary>
    public Task<bool> IsCompanyDocumentOfAsync(
        Guid fileAssetId,
        Guid companyId,
        CancellationToken cancellationToken) =>
        db.FileAssets.AnyAsync(asset =>
            asset.Id == fileAssetId
            && asset.Purpose == "CompanyDocument"
            && asset.OwnerUserId != null
            && db.CompanyMemberships.Any(membership =>
                membership.CompanyId == companyId
                && membership.UserAccountId == asset.OwnerUserId
                && membership.Status == CompanyMembershipStatus.Active),
            cancellationToken);

    public void AddAudit(AuditLog entry) => db.AuditLogs.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
