using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// EF implementation of the governance port. Every vendor query is scoped by the company id the
/// transport validated, so a foreign row is never returned and the route can answer `404`.
/// </summary>
public sealed class CatalogGovernanceStore(SouqSmartDbContext db) : ICatalogGovernanceStore
{
    public async Task<(IReadOnlyList<GovernedProductRow> Items, int TotalCount)> ListVendorProductsAsync(
        VendorProductFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.Products.AsNoTracking()
            .Where(product => product.SubmittedByCompanyId == filter.CompanyId);

        query = ApplyProductFilters(
            query,
            filter.Statuses,
            filter.ReviewStatuses,
            filter.CategoryId,
            filter.BrandId,
            filter.Query,
            awaitingReview: false);

        var total = await query.CountAsync(cancellationToken);
        var products = await Ordered(query, filter.Sort)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (await HydrateAsync(products, cancellationToken), total);
    }

    public async Task<GovernedProductRow?> FindVendorProductAsync(
        Guid companyId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        // Tracked on purpose: UpdateVendorProductHandler edits this row (ApplySharedFields) and relies on
        // SaveChangesAsync to persist it. AsNoTracking left every vendor edit in the response only
        // (found by the S11 persistence audit on real PostgreSQL).
        var product = await db.Products
            .FirstOrDefaultAsync(candidate => candidate.Id == productId
                                              && candidate.SubmittedByCompanyId == companyId,
                cancellationToken);

        return product is null ? null : (await HydrateAsync([product], cancellationToken)).Single();
    }

    public async Task<(IReadOnlyList<GovernedProductRow> Items, int TotalCount)> ListAdminProductsAsync(
        AdminProductFilter filter,
        CancellationToken cancellationToken)
    {
        var query = ApplyProductFilters(
            db.Products.AsNoTracking(),
            filter.Statuses,
            filter.ReviewStatuses,
            filter.CategoryId,
            null,
            filter.Query,
            filter.AwaitingReview);

        if (filter.CompanyId is { } companyId)
        {
            query = query.Where(product => product.SubmittedByCompanyId == companyId);
        }

        var total = await query.CountAsync(cancellationToken);
        var products = await Ordered(query, filter.Sort)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (await HydrateAsync(products, cancellationToken), total);
    }

    public async Task<GovernedProductRow?> FindProductRowAsync(Guid productId, CancellationToken cancellationToken)
    {
        // Tracked on purpose: the admin approve/reject handlers mutate this row (ApplySharedFields,
        // Publish, review state) and rely on SaveChangesAsync to persist it. AsNoTracking left the
        // product Draft in the database while the review status changed (found by the S11 smoke).
        var product = await db.Products
            .FirstOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken);

        return product is null ? null : (await HydrateAsync([product], cancellationToken)).Single();
    }

    public Task<ProductReviewRequest?> FindReviewAsync(Guid reviewRequestId, CancellationToken cancellationToken) =>
        db.ProductReviewRequests.FirstOrDefaultAsync(review => review.Id == reviewRequestId, cancellationToken);

    public Task<ProductReviewRequest?> FindOpenReviewAsync(Guid productId, CancellationToken cancellationToken) =>
        db.ProductReviewRequests
            .Where(review => review.ProductId == productId
                             && review.Status == ProductReviewRequestStatus.Pending)
            .OrderByDescending(review => review.Revision)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountReviewsAsync(Guid productId, CancellationToken cancellationToken) =>
        db.ProductReviewRequests.CountAsync(review => review.ProductId == productId, cancellationToken);

    public Task AddReviewAsync(ProductReviewRequest review, CancellationToken cancellationToken)
    {
        db.ProductReviewRequests.Add(review);
        return Task.CompletedTask;
    }

    public Task<bool> SkuExistsAsync(string sku, CancellationToken cancellationToken) =>
        db.ProductVariants.AnyAsync(variant => variant.Sku.ToLower() == sku.ToLower(), cancellationToken);

    public Task<bool> BarcodeExistsAsync(string barcode, CancellationToken cancellationToken) =>
        db.ProductVariants.AnyAsync(variant => variant.Barcode == barcode, cancellationToken);

    public Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken) =>
        db.Products.AnyAsync(product => product.Slug == slug, cancellationToken);

    public Task<Brand?> FindBrandByNameAsync(string name, CancellationToken cancellationToken)
    {
        var normalized = name.Trim().ToLowerInvariant();

        return db.Brands.AsNoTracking()
            .Where(brand => brand.ArchivedAt == null)
            .FirstOrDefaultAsync(brand => brand.NameAr.ToLower() == normalized
                                          || brand.NameEn.ToLower() == normalized,
                cancellationToken);
    }

    public Task<Category?> FindCategoryByNameAsync(
        string name,
        Guid? parentId,
        CancellationToken cancellationToken)
    {
        var normalized = name.Trim().ToLowerInvariant();

        return db.Categories.AsNoTracking()
            .Where(category => category.ArchivedAt == null && category.ParentId == parentId)
            .FirstOrDefaultAsync(category => category.NameAr.ToLower() == normalized
                                             || category.NameEn.ToLower() == normalized,
                cancellationToken);
    }

    public async Task<(IReadOnlyList<BrandRequestRow> Items, int TotalCount)> ListBrandRequestsAsync(
        BrandRequestFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.BrandRequests.AsNoTracking();

        if (filter.CompanyId is { } companyId)
        {
            query = query.Where(request => request.RequestedByCompanyId == companyId);
        }

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<BrandRequestStatus>(value, true)).ToArray();
            query = query.Where(request => statuses.Contains(request.Status));
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLowerInvariant();
            query = query.Where(request => request.NameAr.ToLower().Contains(term)
                                           || request.NameEn.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(request => request.CreatedAt)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        var companies = await CompanyNamesAsync(
            items.Select(request => request.RequestedByCompanyId).Distinct().ToArray(),
            cancellationToken);

        return (items
            .Select(request => new BrandRequestRow(request, companies.GetValueOrDefault(request.RequestedByCompanyId, string.Empty)))
            .ToArray(), total);
    }

    public Task<BrandRequest?> FindBrandRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.BrandRequests.FirstOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public Task<BrandRequest?> FindOpenBrandRequestAsync(
        Guid companyId,
        string nameEn,
        CancellationToken cancellationToken)
    {
        var normalized = nameEn.Trim().ToLowerInvariant();

        return db.BrandRequests
            .Where(request => request.RequestedByCompanyId == companyId
                              && request.Status == BrandRequestStatus.Pending)
            .FirstOrDefaultAsync(request => request.NameEn.ToLower() == normalized, cancellationToken);
    }

    public Task AddBrandRequestAsync(BrandRequest request, CancellationToken cancellationToken)
    {
        db.BrandRequests.Add(request);
        return Task.CompletedTask;
    }

    public async Task<(IReadOnlyList<CategoryRequestRow> Items, int TotalCount)> ListCategoryRequestsAsync(
        CategoryRequestFilter filter,
        CancellationToken cancellationToken)
    {
        var query = db.CategoryRequests.AsNoTracking();

        if (filter.CompanyId is { } companyId)
        {
            query = query.Where(request => request.RequestedByCompanyId == companyId);
        }

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<CategoryRequestStatus>(value, true)).ToArray();
            query = query.Where(request => statuses.Contains(request.Status));
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLowerInvariant();
            query = query.Where(request => request.NameAr.ToLower().Contains(term)
                                           || request.NameEn.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(request => request.CreatedAt)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        var companies = await CompanyNamesAsync(
            items.Select(request => request.RequestedByCompanyId).Distinct().ToArray(),
            cancellationToken);

        return (items
            .Select(request => new CategoryRequestRow(request, companies.GetValueOrDefault(request.RequestedByCompanyId, string.Empty)))
            .ToArray(), total);
    }

    public Task<CategoryRequest?> FindCategoryRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.CategoryRequests.FirstOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public Task<CategoryRequest?> FindOpenCategoryRequestAsync(
        Guid companyId,
        Guid? parentId,
        string nameEn,
        CancellationToken cancellationToken)
    {
        var normalized = nameEn.Trim().ToLowerInvariant();

        return db.CategoryRequests
            .Where(request => request.RequestedByCompanyId == companyId
                              && request.ParentCategoryId == parentId
                              && request.Status == CategoryRequestStatus.Pending)
            .FirstOrDefaultAsync(request => request.NameEn.ToLower() == normalized, cancellationToken);
    }

    public Task AddCategoryRequestAsync(CategoryRequest request, CancellationToken cancellationToken)
    {
        db.CategoryRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task<ProductImportJob?> FindImportJobAsync(
        Guid companyId,
        Guid jobId,
        CancellationToken cancellationToken) =>
        db.ProductImportJobs.FirstOrDefaultAsync(job => job.Id == jobId && job.CompanyId == companyId, cancellationToken);

    public Task<ProductImportJob?> FindImportJobByFileAsync(
        Guid companyId,
        Guid fileAssetId,
        CancellationToken cancellationToken) =>
        db.ProductImportJobs
            .Where(job => job.CompanyId == companyId && job.FileAssetId == fileAssetId)
            .OrderByDescending(job => job.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddImportJobAsync(ProductImportJob job, CancellationToken cancellationToken)
    {
        db.ProductImportJobs.Add(job);
        return Task.CompletedTask;
    }

    public Task<CompatibilityRule?> FindPublishedRuleAsync(
        Guid sourceProductId,
        Guid targetProductId,
        DateTimeOffset at,
        CancellationToken cancellationToken) =>
        db.CompatibilityRules.AsNoTracking()
            .Where(rule => rule.SourceProductId == sourceProductId
                           && rule.TargetProductId == targetProductId
                           && rule.Status == CompatibilityRuleStatus.Published
                           && rule.EffectiveFrom <= at
                           && (rule.EffectiveTo == null || rule.EffectiveTo > at))
            .OrderByDescending(rule => rule.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddCompatibilityRuleAsync(CompatibilityRule rule, CancellationToken cancellationToken)
    {
        db.CompatibilityRules.Add(rule);
        return Task.CompletedTask;
    }

    public Task AddCompatibilityAsync(ProductCompatibility compatibility, CancellationToken cancellationToken)
    {
        db.ProductCompatibilities.Add(compatibility);
        return Task.CompletedTask;
    }

    public Task AddProductAsync(Product product, CancellationToken cancellationToken)
    {
        db.Products.Add(product);
        return Task.CompletedTask;
    }

    public Task AddVariantAsync(ProductVariant variant, CancellationToken cancellationToken)
    {
        db.ProductVariants.Add(variant);
        return Task.CompletedTask;
    }

    public Task AddMediaAsync(ProductMedia media, CancellationToken cancellationToken)
    {
        db.ProductMedia.Add(media);
        return Task.CompletedTask;
    }

    public Task AddBrandAsync(Brand brand, CancellationToken cancellationToken)
    {
        db.Brands.Add(brand);
        return Task.CompletedTask;
    }

    public Task AddCategoryAsync(Category category, CancellationToken cancellationToken)
    {
        db.Categories.Add(category);
        return Task.CompletedTask;
    }

    public void AddAudit(AuditLog entry) => db.AuditLogs.Add(entry);

    public void AddNotification(Notification notification) => db.Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    private IQueryable<Product> ApplyProductFilters(
        IQueryable<Product> query,
        IReadOnlyCollection<string> statuses,
        IReadOnlyCollection<string> reviewStatuses,
        Guid? categoryId,
        Guid? brandId,
        string? text,
        bool awaitingReview)
    {
        if (statuses.Count > 0)
        {
            var parsed = statuses.Select(value => Enum.Parse<ProductStatus>(value, true)).ToArray();
            query = query.Where(product => parsed.Contains(product.Status));
        }

        if (categoryId is { } category)
        {
            query = query.Where(product => product.CategoryId == category);
        }

        if (brandId is { } brand)
        {
            query = query.Where(product => product.BrandId == brand);
        }

        if (!string.IsNullOrWhiteSpace(text))
        {
            var term = Domain.Catalog.SearchText.Normalize(text);
            query = query.Where(product => product.SearchText.Contains(term));
        }

        if (reviewStatuses.Count > 0)
        {
            var parsed = reviewStatuses
                .Select(value => Enum.Parse<ProductReviewRequestStatus>(value, true))
                .ToArray();

            query = query.Where(product => db.ProductReviewRequests.Any(review =>
                review.ProductId == product.Id
                && parsed.Contains(review.Status)
                && review.Revision == db.ProductReviewRequests
                    .Where(candidate => candidate.ProductId == product.Id)
                    .Max(candidate => candidate.Revision)));
        }

        if (awaitingReview)
        {
            query = query.Where(product => db.ProductReviewRequests.Any(review =>
                review.ProductId == product.Id
                && review.Status == ProductReviewRequestStatus.Pending));
        }

        return query;
    }

    /// <summary>The keyset-free offset order of the two list routes; the default is `-updatedAt`.</summary>
    private IQueryable<Product> Ordered(IQueryable<Product> query, string sort) => sort switch
    {
        "createdAt" => query.OrderByDescending(product => product.CreatedAt),
        "name" => query.OrderBy(product => product.NameEn),
        "status" => query.OrderBy(product => product.Status).ThenByDescending(product => product.CreatedAt),
        "submittedAt" => query
            .OrderByDescending(product => db.ProductReviewRequests
                .Where(review => review.ProductId == product.Id)
                .Max(review => (DateTimeOffset?)review.CreatedAt))
            .ThenByDescending(product => product.CreatedAt),
        _ => query
            .OrderByDescending(product => product.UpdatedAt ?? product.CreatedAt)
            .ThenBy(product => product.Id),
    };

    private async Task<IReadOnlyList<GovernedProductRow>> HydrateAsync(
        IReadOnlyList<Product> products,
        CancellationToken cancellationToken)
    {
        if (products.Count == 0)
        {
            return [];
        }

        var ids = products.Select(product => product.Id).ToArray();
        var brandIds = products.Where(product => product.BrandId != null)
            .Select(product => product.BrandId!.Value)
            .Distinct()
            .ToArray();
        var categoryIds = products.Select(product => product.CategoryId).Distinct().ToArray();
        var companyIds = products.Where(product => product.SubmittedByCompanyId != null)
            .Select(product => product.SubmittedByCompanyId!.Value)
            .Distinct()
            .ToArray();

        var brands = await db.Brands.AsNoTracking()
            .Where(brand => brandIds.Contains(brand.Id))
            .ToDictionaryAsync(brand => brand.Id, cancellationToken);
        var categories = await db.Categories.AsNoTracking()
            .Where(category => categoryIds.Contains(category.Id))
            .ToDictionaryAsync(category => category.Id, cancellationToken);
        var primaryImages = await db.ProductMedia.AsNoTracking()
            .Where(media => ids.Contains(media.ProductId) && media.IsPrimary && media.ArchivedAt == null)
            .ToDictionaryAsync(media => media.ProductId, cancellationToken);
        var variants = await db.ProductVariants.AsNoTracking()
            .Where(variant => ids.Contains(variant.ProductId) && variant.ArchivedAt == null)
            .Select(variant => new { variant.ProductId, variant.Sku })
            .ToListAsync(cancellationToken);
        var reviews = await db.ProductReviewRequests.AsNoTracking()
            .Where(review => ids.Contains(review.ProductId))
            .OrderByDescending(review => review.Revision)
            .ToListAsync(cancellationToken);
        var companies = await CompanyNamesAsync(companyIds, cancellationToken);

        return products.Select(product =>
        {
            var skus = variants
                .Where(variant => variant.ProductId == product.Id)
                .Select(variant => variant.Sku)
                .ToArray();

            return new GovernedProductRow(
                product,
                product.BrandId is { } brandId && brands.TryGetValue(brandId, out var brand) ? brand : null,
                categories[product.CategoryId],
                reviews.FirstOrDefault(review => review.ProductId == product.Id),
                skus.Length,
                primaryImages.TryGetValue(product.Id, out var image) ? image : null,
                skus,
                product.SubmittedByCompanyId is { } companyId
                    ? companies.GetValueOrDefault(companyId)
                    : null);
        }).ToArray();
    }

    private async Task<Dictionary<Guid, string>> CompanyNamesAsync(
        IReadOnlyCollection<Guid> companyIds,
        CancellationToken cancellationToken) =>
        companyIds.Count == 0
            ? []
            : await db.Companies.AsNoTracking()
                .Where(company => companyIds.Contains(company.Id))
                .Select(company => new { company.Id, company.DisplayNameEn })
                .ToDictionaryAsync(row => row.Id, row => row.DisplayNameEn, cancellationToken);
}
