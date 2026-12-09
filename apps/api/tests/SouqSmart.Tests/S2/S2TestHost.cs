using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Tests.S1;

namespace SouqSmart.Tests.S2;

/// <summary>
/// In-memory company port. Behaviour matches the EF store for the operations S2 uses, so the
/// HTTP tests exercise the real handlers, the real authorization behaviour and the real
/// session handler (including the per-request membership re-check).
/// </summary>
public sealed class InMemoryCompanyStore : ICompanyStore
{
    public List<Company> Companies { get; } = [];

    public List<CompanyType> Types { get; } = [];

    public List<CompanyMembership> Memberships { get; } = [];

    public List<CompanyDocument> Documents { get; } = [];

    public List<CompanyBadge> Badges { get; } = [];

    public List<ServiceArea> Areas { get; } = [];

    public List<CompanyApprovalReview> Reviews { get; } = [];

    public List<AuditLog> AuditEntries { get; } = [];

    public List<Notification> Notifications { get; } = [];

    public InMemoryCompanyStore() => Types.Add(CompanyType.Create(
        Guid.Parse("0192f000-0000-7000-8000-0000000000a1"), "Vendor", "بائع", "Vendor", 1));

    public Task<Company?> FindByIdAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(Companies.FirstOrDefault(company => company.Id == companyId));

    public Task<Company?> FindPublicAsync(string idOrSlug, CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        return Task.FromResult(Companies.FirstOrDefault(company =>
            company.Status == CompanyStatus.Approved
            && (isId ? company.Id == id : company.Slug == slug)));
    }

    public Task<(IReadOnlyList<Company> Items, int TotalCount)> ListPublicAsync(
        CompanyListFilter filter,
        CancellationToken cancellationToken)
    {
        var query = Companies.Where(company => company.Status == CompanyStatus.Approved);

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            query = query.Where(company =>
                company.DisplayNameEn.Contains(filter.Query, StringComparison.OrdinalIgnoreCase));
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
            _ => query.OrderByDescending(company => company.RatingAverage),
        };

        var matching = query.ToArray();
        var page = matching.Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<Company>, int)>((page, matching.Length));
    }

    public Task<(IReadOnlyList<Company> Items, int TotalCount)> ListForAdminAsync(
        AdminCompanyFilter filter,
        CancellationToken cancellationToken)
    {
        var query = Companies.AsEnumerable();

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<CompanyStatus>(value, true)).ToArray();
            query = query.Where(company => statuses.Contains(company.Status));
        }

        if (filter.AwaitingReview)
        {
            query = query.Where(company => company.Status == CompanyStatus.PendingReview);
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            query = query.Where(company => company.DisplayNameEn.Contains(filter.Query, StringComparison.OrdinalIgnoreCase));
        }

        var matching = query.ToArray();
        var page = matching.Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<Company>, int)>((page, matching.Length));
    }

    public Task AddCompanyAsync(Company company, CancellationToken cancellationToken)
    {
        Companies.Add(company);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CompanyType>> ListCompanyTypesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CompanyType>>(Types);

    public Task<CompanyType?> FindCompanyTypeAsync(Guid companyTypeId, CancellationToken cancellationToken) =>
        Task.FromResult(Types.FirstOrDefault(type => type.Id == companyTypeId));

    public Task<IReadOnlyList<CompanyMembership>> ListActiveMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CompanyMembership>>(Memberships
            .Where(membership => membership.UserAccountId == userId && membership.IsActive)
            .ToArray());

    public Task<CompanyMembership?> FindActiveMembershipAsync(
        Guid userId,
        Guid companyId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Memberships.FirstOrDefault(membership =>
            membership.UserAccountId == userId && membership.CompanyId == companyId && membership.IsActive));

    public Task AddMembershipAsync(CompanyMembership membership, CancellationToken cancellationToken)
    {
        Memberships.Add(membership);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CompanyMembership>> ListMembershipsOfCompanyAsync(
        Guid companyId,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CompanyMembership>>(Memberships
            .Where(membership => membership.CompanyId == companyId)
            .ToArray());

    public Task<bool> UserOwnsCompanyAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Memberships.Any(membership =>
            membership.UserAccountId == userId && membership.IsOwner));

    public Task<int> CountActiveOwnersAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(Memberships.Count(membership => membership.CompanyId == companyId && membership.IsOwner));

    public Task<IReadOnlyList<CompanyDocument>> ListDocumentsAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CompanyDocument>>(Documents
            .Where(document => document.CompanyId == companyId)
            .OrderByDescending(document => document.CreatedAt)
            .ToArray());

    public Task AddDocumentAsync(CompanyDocument document, CancellationToken cancellationToken)
    {
        Documents.Add(document);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CompanyBadge>> ListBadgesAsync(
        IReadOnlyCollection<Guid> companyIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CompanyBadge>>(Badges
            .Where(badge => companyIds.Contains(badge.CompanyId))
            .ToArray());

    public Task<IReadOnlyList<ServiceArea>> ListServiceAreasAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ServiceArea>>(Areas
            .Where(area => area.CompanyId == companyId)
            .ToArray());

    public Task<CompanyApprovalReview?> FindOpenReviewAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(Reviews
            .Where(review => review.CompanyId == companyId && review.Status == ApprovalReviewStatus.Pending)
            .OrderByDescending(review => review.Revision)
            .FirstOrDefault());

    public Task<int> CountReviewsAsync(Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(Reviews.Count(review => review.CompanyId == companyId));

    public Task AddReviewAsync(CompanyApprovalReview review, CancellationToken cancellationToken)
    {
        Reviews.Add(review);
        return Task.CompletedTask;
    }

    public void AddAudit(AuditLog entry) => AuditEntries.Add(entry);

    public void AddNotification(Notification notification) => Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>In-memory file asset port; ownership is enforced exactly like the EF store.</summary>
public sealed class InMemoryFileAssetStore : IFileAssetStore
{
    public List<FileAsset> Assets { get; } = [];

    public List<AuditLog> AuditEntries { get; } = [];

    public Func<Guid, Guid, bool> IsCompanyDocumentOf { get; set; } = (_, _) => false;

    public Task AddAsync(FileAsset asset, CancellationToken cancellationToken)
    {
        Assets.Add(asset);
        return Task.CompletedTask;
    }

    public Task<FileAsset?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Assets.FirstOrDefault(asset => asset.Id == id));

    public Task<FileAsset?> FindOwnedAsync(Guid id, Guid ownerUserId, CancellationToken cancellationToken) =>
        Task.FromResult(Assets.FirstOrDefault(asset => asset.Id == id && asset.OwnerUserId == ownerUserId));

    public Task<bool> IsCompanyDocumentOfAsync(Guid fileAssetId, Guid companyId, CancellationToken cancellationToken) =>
        Task.FromResult(IsCompanyDocumentOf(fileAssetId, companyId));

    public void AddAudit(AuditLog entry) => AuditEntries.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>The S1 host plus the S2 ports and a few seeding helpers.</summary>
public sealed class S2TestHost : S1TestHost
{
    public InMemoryCompanyStore Companies { get; } = new();

    public InMemoryFileAssetStore Files { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ICompanyStore>(Companies);
            services.AddSingleton<IFileAssetStore>(Files);
        });
    }

    /// <summary>Creates a company with an owner, and drives it to <c>Approved</c> when asked.</summary>
    public async Task<(Company Company, Guid OwnerId)> SeedCompanyAsync(
        string email,
        bool approved = true,
        string nameEn = "Seed Vendor")
    {
        var user = Identity.Users.Single(candidate => candidate.Email == email);
        var now = Clock.UtcNow;

        var company = Company.CreateDraft(
            $"{nameEn.ToLowerInvariant().Replace(' ', '-')}-{Guid.NewGuid():N}"[..24],
            $"{nameEn} AR",
            nameEn,
            $"{nameEn} AR",
            nameEn,
            Companies.Types[0].Id,
            email,
            "+201000000000",
            null,
            null,
            now);

        company.UpdateProfile(company.DisplayNameAr, company.DisplayNameEn, "وصف", "Description",
            company.Phone, company.Email, null, null, "Cairo", "Nasr City", "1 Street", null, null, null, now);

        await Companies.AddCompanyAsync(company, default);
        await Companies.AddMembershipAsync(CompanyMembership.Owner(company.Id, user.Id, now), default);
        await Identity.EnsureRoleAsync(user.Id, RoleCodes.Vendor, now, default);

        if (approved)
        {
            company.Submit(now);

            foreach (var type in Company.RequiredDocuments)
            {
                await Companies.AddDocumentAsync(
                    CompanyDocument.Submit(company.Id, Guid.NewGuid(), type, now), default);
            }

            company.Approve(Guid.NewGuid(), now);

            foreach (var document in await Companies.ListDocumentsAsync(company.Id, default))
            {
                document.MarkVerified(Guid.NewGuid(), now);
            }
        }

        return (company, user.Id);
    }

    /// <summary>A file asset a member of the company uploaded as a company document.</summary>
    public FileAsset SeedCompanyDocumentFile(Guid ownerUserId)
    {
        var asset = FileAsset.Declare(ownerUserId, "CompanyDocument", "tax.pdf", "application/pdf", 1024, Clock.UtcNow);
        asset.MarkUploaded($"seed/{asset.Id:N}", Clock.UtcNow);
        Files.Assets.Add(asset);
        Files.IsCompanyDocumentOf = (fileAssetId, companyId) =>
            Files.Assets.Any(candidate => candidate.Id == fileAssetId)
            && Companies.Memberships.Any(membership =>
                membership.CompanyId == companyId
                && membership.UserAccountId == ownerUserId
                && membership.IsActive);

        return asset;
    }
}
