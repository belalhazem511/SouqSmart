using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S3;

namespace SouqSmart.Tests.S4;

/// <summary>Import limits a test can lower; the production default is the app settings class.</summary>
public sealed class FixedCatalogSettings : ICatalogSettings
{
    public int ImportMaxRows { get; set; } = 500;

    public TimeSpan ImportPreviewLifetime { get; set; } = TimeSpan.FromHours(24);
}

/// <summary>
/// In-memory governance port that mirrors the EF store's scoping rule: a vendor read takes the
/// company id and never returns another company's row. The catalogue lists are shared with the
/// S3 store, so a handler that writes a product is visible to the public catalogue rules.
/// </summary>
public sealed class InMemoryGovernanceStore(InMemoryCatalogStore catalog) : ICatalogGovernanceStore
{
    public List<ProductReviewRequest> Reviews { get; } = [];

    public List<BrandRequest> BrandRequests { get; } = [];

    public List<CategoryRequest> CategoryRequests { get; } = [];

    public List<ProductImportJob> ImportJobs { get; } = [];

    public List<CompatibilityRule> Rules { get; } = [];

    public List<ProductCompatibility> Compatibilities { get; } = [];

    public List<AuditLog> AuditEntries { get; } = [];

    public List<Notification> Notifications { get; } = [];

    public Task<(IReadOnlyList<GovernedProductRow> Items, int TotalCount)> ListVendorProductsAsync(
        VendorProductFilter filter,
        CancellationToken cancellationToken)
    {
        var query = catalog.Products.Where(product => product.SubmittedByCompanyId == filter.CompanyId);

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<ProductStatus>(value, true)).ToArray();
            query = query.Where(product => statuses.Contains(product.Status));
        }

        if (filter.ReviewStatuses.Count > 0)
        {
            var statuses = filter.ReviewStatuses
                .Select(value => Enum.Parse<ProductReviewRequestStatus>(value, true))
                .ToArray();
            query = query.Where(product => LatestReview(product.Id) is { } review && statuses.Contains(review.Status));
        }

        if (filter.CategoryId is { } categoryId)
        {
            query = query.Where(product => product.CategoryId == categoryId);
        }

        if (filter.BrandId is { } brandId)
        {
            query = query.Where(product => product.BrandId == brandId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            query = query.Where(product =>
                product.NameEn.Contains(filter.Query, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = filter.Sort switch
        {
            "createdAt" => query.OrderByDescending(product => product.CreatedAt),
            "name" => query.OrderBy(product => product.NameEn, StringComparer.Ordinal),
            "status" => query.OrderBy(product => product.Status).ThenByDescending(product => product.CreatedAt),
            _ => query.OrderByDescending(product => product.UpdatedAt ?? product.CreatedAt),
        };

        var matching = ordered.ToArray();
        var page = matching.Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<GovernedProductRow>, int)>((Hydrate(page), matching.Length));
    }

    public Task<GovernedProductRow?> FindVendorProductAsync(
        Guid companyId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        var product = catalog.Products.FirstOrDefault(candidate =>
            candidate.Id == productId && candidate.SubmittedByCompanyId == companyId);

        return Task.FromResult(product is null ? null : Hydrate([product]).Single());
    }

    public Task<(IReadOnlyList<GovernedProductRow> Items, int TotalCount)> ListAdminProductsAsync(
        AdminProductFilter filter,
        CancellationToken cancellationToken)
    {
        var query = catalog.Products.AsEnumerable();

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<ProductStatus>(value, true)).ToArray();
            query = query.Where(product => statuses.Contains(product.Status));
        }

        if (filter.CompanyId is { } companyId)
        {
            query = query.Where(product => product.SubmittedByCompanyId == companyId);
        }

        if (filter.CategoryId is { } categoryId)
        {
            query = query.Where(product => product.CategoryId == categoryId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            query = query.Where(product => product.NameEn.Contains(filter.Query, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.ReviewStatuses.Count > 0)
        {
            var statuses = filter.ReviewStatuses
                .Select(value => Enum.Parse<ProductReviewRequestStatus>(value, true))
                .ToArray();
            query = query.Where(product => LatestReview(product.Id) is { } review && statuses.Contains(review.Status));
        }

        if (filter.AwaitingReview)
        {
            query = query.Where(product => LatestReview(product.Id) is
            {
                Status: ProductReviewRequestStatus.Pending,
            });
        }

        var matching = query.OrderByDescending(product => LatestReview(product.Id)?.CreatedAt ?? product.CreatedAt).ToArray();
        var page = matching.Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<GovernedProductRow>, int)>((Hydrate(page), matching.Length));
    }

    public Task<GovernedProductRow?> FindProductRowAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = catalog.Products.FirstOrDefault(candidate => candidate.Id == productId);

        return Task.FromResult(product is null ? null : Hydrate([product]).Single());
    }

    public Task<ProductReviewRequest?> FindReviewAsync(Guid reviewRequestId, CancellationToken cancellationToken) =>
        Task.FromResult(Reviews.FirstOrDefault(review => review.Id == reviewRequestId));

    public Task<ProductReviewRequest?> FindOpenReviewAsync(Guid productId, CancellationToken cancellationToken) =>
        Task.FromResult(LatestReview(productId) is { Status: ProductReviewRequestStatus.Pending } review
            ? review
            : null);

    public Task<int> CountReviewsAsync(Guid productId, CancellationToken cancellationToken) =>
        Task.FromResult(Reviews.Count(review => review.ProductId == productId));

    public Task AddReviewAsync(ProductReviewRequest review, CancellationToken cancellationToken)
    {
        Reviews.Add(review);
        return Task.CompletedTask;
    }

    public Task<bool> SkuExistsAsync(string sku, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Variants.Any(variant =>
            string.Equals(variant.Sku, sku, StringComparison.OrdinalIgnoreCase)));

    public Task<bool> BarcodeExistsAsync(string barcode, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Variants.Any(variant => variant.Barcode == barcode));

    public Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Products.Any(product => product.Slug == slug));

    public Task<Brand?> FindBrandByNameAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Brands.FirstOrDefault(brand =>
            brand.ArchivedAt is null
            && (string.Equals(brand.NameAr, name.Trim(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(brand.NameEn, name.Trim(), StringComparison.OrdinalIgnoreCase))));

    public Task<Category?> FindCategoryByNameAsync(
        string name,
        Guid? parentId,
        CancellationToken cancellationToken) =>
        Task.FromResult(catalog.Categories.FirstOrDefault(category =>
            category.ArchivedAt is null
            && category.ParentId == parentId
            && (string.Equals(category.NameAr, name.Trim(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(category.NameEn, name.Trim(), StringComparison.OrdinalIgnoreCase))));

    public Task<(IReadOnlyList<BrandRequestRow> Items, int TotalCount)> ListBrandRequestsAsync(
        BrandRequestFilter filter,
        CancellationToken cancellationToken)
    {
        var query = BrandRequests.AsEnumerable();

        if (filter.CompanyId is { } companyId)
        {
            query = query.Where(request => request.RequestedByCompanyId == companyId);
        }

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<BrandRequestStatus>(value, true)).ToArray();
            query = query.Where(request => statuses.Contains(request.Status));
        }

        var matching = query.OrderByDescending(request => request.CreatedAt).ToArray();
        var page = matching.Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<BrandRequestRow>, int)>((
            page.Select(request => new BrandRequestRow(request, CompanyName(request.RequestedByCompanyId))).ToArray(),
            matching.Length));
    }

    public Task<BrandRequest?> FindBrandRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        Task.FromResult(BrandRequests.FirstOrDefault(request => request.Id == requestId));

    public Task<BrandRequest?> FindOpenBrandRequestAsync(
        Guid companyId,
        string nameEn,
        CancellationToken cancellationToken) =>
        Task.FromResult(BrandRequests.FirstOrDefault(request =>
            request.RequestedByCompanyId == companyId
            && request.Status == BrandRequestStatus.Pending
            && string.Equals(request.NameEn, nameEn.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task AddBrandRequestAsync(BrandRequest request, CancellationToken cancellationToken)
    {
        BrandRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<CategoryRequestRow> Items, int TotalCount)> ListCategoryRequestsAsync(
        CategoryRequestFilter filter,
        CancellationToken cancellationToken)
    {
        var query = CategoryRequests.AsEnumerable();

        if (filter.CompanyId is { } companyId)
        {
            query = query.Where(request => request.RequestedByCompanyId == companyId);
        }

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.Select(value => Enum.Parse<CategoryRequestStatus>(value, true)).ToArray();
            query = query.Where(request => statuses.Contains(request.Status));
        }

        var matching = query.OrderByDescending(request => request.CreatedAt).ToArray();
        var page = matching.Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<CategoryRequestRow>, int)>((
            page.Select(request => new CategoryRequestRow(request, CompanyName(request.RequestedByCompanyId))).ToArray(),
            matching.Length));
    }

    public Task<CategoryRequest?> FindCategoryRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        Task.FromResult(CategoryRequests.FirstOrDefault(request => request.Id == requestId));

    public Task<CategoryRequest?> FindOpenCategoryRequestAsync(
        Guid companyId,
        Guid? parentId,
        string nameEn,
        CancellationToken cancellationToken) =>
        Task.FromResult(CategoryRequests.FirstOrDefault(request =>
            request.RequestedByCompanyId == companyId
            && request.ParentCategoryId == parentId
            && request.Status == CategoryRequestStatus.Pending
            && string.Equals(request.NameEn, nameEn.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task AddCategoryRequestAsync(CategoryRequest request, CancellationToken cancellationToken)
    {
        CategoryRequests.Add(request);
        return Task.CompletedTask;
    }

    public Task<ProductImportJob?> FindImportJobAsync(
        Guid companyId,
        Guid jobId,
        CancellationToken cancellationToken) =>
        Task.FromResult(ImportJobs.FirstOrDefault(job => job.Id == jobId && job.CompanyId == companyId));

    public Task<ProductImportJob?> FindImportJobByFileAsync(
        Guid companyId,
        Guid fileAssetId,
        CancellationToken cancellationToken) =>
        Task.FromResult(ImportJobs
            .Where(job => job.CompanyId == companyId && job.FileAssetId == fileAssetId)
            .OrderByDescending(job => job.CreatedAt)
            .FirstOrDefault());

    public Task AddImportJobAsync(ProductImportJob job, CancellationToken cancellationToken)
    {
        ImportJobs.Add(job);
        return Task.CompletedTask;
    }

    public Task<CompatibilityRule?> FindPublishedRuleAsync(
        Guid sourceProductId,
        Guid targetProductId,
        DateTimeOffset at,
        CancellationToken cancellationToken) =>
        Task.FromResult(Rules
            .Where(rule => rule.SourceProductId == sourceProductId
                           && rule.TargetProductId == targetProductId
                           && rule.Status == CompatibilityRuleStatus.Published
                           && rule.EffectiveFrom <= at
                           && (rule.EffectiveTo == null || rule.EffectiveTo > at))
            .OrderByDescending(rule => rule.EffectiveFrom)
            .FirstOrDefault());

    public Task AddCompatibilityRuleAsync(CompatibilityRule rule, CancellationToken cancellationToken)
    {
        Rules.Add(rule);
        return Task.CompletedTask;
    }

    public Task AddCompatibilityAsync(ProductCompatibility compatibility, CancellationToken cancellationToken)
    {
        Compatibilities.Add(compatibility);
        return Task.CompletedTask;
    }

    public Task AddProductAsync(Product product, CancellationToken cancellationToken)
    {
        catalog.Products.Add(product);
        return Task.CompletedTask;
    }

    public Task AddVariantAsync(ProductVariant variant, CancellationToken cancellationToken)
    {
        catalog.Variants.Add(variant);
        return Task.CompletedTask;
    }

    public Task AddMediaAsync(ProductMedia media, CancellationToken cancellationToken)
    {
        catalog.Media.Add(media);
        return Task.CompletedTask;
    }

    public Task AddBrandAsync(Brand brand, CancellationToken cancellationToken)
    {
        catalog.Brands.Add(brand);
        return Task.CompletedTask;
    }

    public Task AddCategoryAsync(Category category, CancellationToken cancellationToken)
    {
        catalog.Categories.Add(category);
        return Task.CompletedTask;
    }

    public void AddAudit(AuditLog entry) => AuditEntries.Add(entry);

    public void AddNotification(Notification notification) => Notifications.Add(notification);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private ProductReviewRequest? LatestReview(Guid productId) =>
        Reviews
            .Where(review => review.ProductId == productId)
            .OrderByDescending(review => review.Revision)
            .FirstOrDefault();

    private string CompanyName(Guid companyId) =>
        catalog.Products.FirstOrDefault(product => product.SubmittedByCompanyId == companyId)?.Slug ?? "seed-vendor";

    private IReadOnlyList<GovernedProductRow> Hydrate(IEnumerable<Product> products) =>
        products.Select(product =>
        {
            var variants = catalog.Variants
                .Where(variant => variant.ProductId == product.Id && variant.ArchivedAt is null)
                .ToArray();

            return new GovernedProductRow(
                product,
                product.BrandId is { } brandId
                    ? catalog.Brands.FirstOrDefault(brand => brand.Id == brandId)
                    : null,
                catalog.Categories.Single(category => category.Id == product.CategoryId),
                LatestReview(product.Id),
                variants.Length,
                catalog.Media.FirstOrDefault(media =>
                    media.ProductId == product.Id && media.IsPrimary && media.ArchivedAt is null),
                variants.Select(variant => variant.Sku).ToArray(),
                null);
        }).ToArray();
}

/// <summary>The S3 host plus the governance ports and the vendor/admin seeding helpers S4 needs.</summary>
public sealed class S4TestHost : S3TestHost
{
    public FixedCatalogSettings Settings { get; } = new();

    private InMemoryGovernanceStore? _governance;

    public InMemoryGovernanceStore Governance => _governance ??= new InMemoryGovernanceStore(Catalog);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ICatalogGovernanceStore>(Governance);
            services.AddSingleton<ICatalogSettings>(Settings);
        });
    }

    /// <summary>A file asset the given user owns, so `media` and import previews pass the ownership check.</summary>
    public FileAsset SeedOwnedFile(Guid ownerUserId, string kind = "ProductImage")
    {
        var asset = FileAsset.Declare(ownerUserId, kind, "asset.jpg", "image/jpeg", 2048, Clock.UtcNow);
        asset.MarkUploaded($"seed/{asset.Id:N}", Clock.UtcNow);
        Files.Assets.Add(asset);

        return asset;
    }

    /// <summary>A published product submitted by the company, with one variant and one image.</summary>
    public Product SeedCompanyProduct(
        Guid companyId,
        Guid categoryId,
        string nameEn = "Vendor phone",
        string sku = "VENDOR-1",
        Guid? brandId = null)
    {
        var product = Product.Create(
            $"{nameEn.ToLowerInvariant().Replace(' ', '-')}-{Guid.NewGuid():N}"[..40],
            $"{nameEn} عربي",
            nameEn,
            "وصف قصير",
            "Short description",
            "وصف كامل",
            "Full description",
            brandId,
            categoryId,
            companyId,
            Clock.UtcNow);

        Catalog.Products.Add(product);
        Catalog.Variants.Add(ProductVariant.Create(
            product.Id,
            $"{sku}-{product.Id:N}"[..30],
            nameEn,
            nameEn,
            null,
            new Dictionary<string, string>(),
            null,
            null,
            null,
            null,
            true,
            Clock.UtcNow));
        Catalog.Media.Add(ProductMedia.Create(
            product.Id,
            Guid.NewGuid(),
            ProductMediaType.Image,
            0,
            null,
            null,
            true,
            Clock.UtcNow));

        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Clock.UtcNow);

        return product;
    }
}
