using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>Offset paging and the closed filter set of `GET /vendor/products`.</summary>
public sealed record VendorProductFilter(
    Guid CompanyId,
    IReadOnlyCollection<string> Statuses,
    IReadOnlyCollection<string> ReviewStatuses,
    Guid? CategoryId,
    Guid? BrandId,
    string? Query,
    string Sort,
    int PageIndex,
    int PageSize);

/// <summary>Offset paging and the closed filter set of `GET /admin/products`.</summary>
public sealed record AdminProductFilter(
    IReadOnlyCollection<string> Statuses,
    IReadOnlyCollection<string> ReviewStatuses,
    Guid? CompanyId,
    Guid? CategoryId,
    string? Query,
    bool AwaitingReview,
    string Sort,
    int PageIndex,
    int PageSize);

public sealed record BrandRequestFilter(
    Guid? CompanyId,
    IReadOnlyCollection<string> Statuses,
    string? Query,
    int PageIndex,
    int PageSize);

public sealed record CategoryRequestFilter(
    Guid? CompanyId,
    IReadOnlyCollection<string> Statuses,
    string? Query,
    int PageIndex,
    int PageSize);

/// <summary>A product with the rows a vendor/admin list needs, loaded in one query.</summary>
public sealed record GovernedProductRow(
    Product Product,
    Brand? Brand,
    Category Category,
    ProductReviewRequest? LatestReview,
    int VariantCount,
    ProductMedia? PrimaryImage,
    string[] Skus,
    string? CompanyNameEn);

/// <summary>A request row with the requesting company's display name, for the admin queue.</summary>
public sealed record BrandRequestRow(BrandRequest Request, string CompanyNameEn);

public sealed record CategoryRequestRow(CategoryRequest Request, string CompanyNameEn);

/// <summary>
/// Write port of the governance cluster. Vendor reads take the company id the transport already
/// validated, so a foreign row can never be reached through a client-supplied id (INV-03).
/// </summary>
public interface ICatalogGovernanceStore
{
    Task<(IReadOnlyList<GovernedProductRow> Items, int TotalCount)> ListVendorProductsAsync(
        VendorProductFilter filter,
        CancellationToken cancellationToken);

    /// <summary>Null when the product is not this company's submission (the route answers `404`).</summary>
    Task<GovernedProductRow?> FindVendorProductAsync(
        Guid companyId,
        Guid productId,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<GovernedProductRow> Items, int TotalCount)> ListAdminProductsAsync(
        AdminProductFilter filter,
        CancellationToken cancellationToken);

    Task<GovernedProductRow?> FindProductRowAsync(Guid productId, CancellationToken cancellationToken);

    Task<ProductReviewRequest?> FindReviewAsync(Guid reviewRequestId, CancellationToken cancellationToken);

    Task<ProductReviewRequest?> FindOpenReviewAsync(Guid productId, CancellationToken cancellationToken);

    Task<int> CountReviewsAsync(Guid productId, CancellationToken cancellationToken);

    Task AddReviewAsync(ProductReviewRequest review, CancellationToken cancellationToken);

    Task<bool> SkuExistsAsync(string sku, CancellationToken cancellationToken);

    Task<bool> BarcodeExistsAsync(string barcode, CancellationToken cancellationToken);

    Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken);

    Task<Brand?> FindBrandByNameAsync(string name, CancellationToken cancellationToken);

    Task<Category?> FindCategoryByNameAsync(string name, Guid? parentId, CancellationToken cancellationToken);

    Task<(IReadOnlyList<BrandRequestRow> Items, int TotalCount)> ListBrandRequestsAsync(
        BrandRequestFilter filter,
        CancellationToken cancellationToken);

    Task<BrandRequest?> FindBrandRequestAsync(Guid requestId, CancellationToken cancellationToken);

    Task<BrandRequest?> FindOpenBrandRequestAsync(
        Guid companyId,
        string nameEn,
        CancellationToken cancellationToken);

    Task AddBrandRequestAsync(BrandRequest request, CancellationToken cancellationToken);

    Task<(IReadOnlyList<CategoryRequestRow> Items, int TotalCount)> ListCategoryRequestsAsync(
        CategoryRequestFilter filter,
        CancellationToken cancellationToken);

    Task<CategoryRequest?> FindCategoryRequestAsync(Guid requestId, CancellationToken cancellationToken);

    Task<CategoryRequest?> FindOpenCategoryRequestAsync(
        Guid companyId,
        Guid? parentId,
        string nameEn,
        CancellationToken cancellationToken);

    Task AddCategoryRequestAsync(CategoryRequest request, CancellationToken cancellationToken);

    Task<ProductImportJob?> FindImportJobAsync(Guid companyId, Guid jobId, CancellationToken cancellationToken);

    Task<ProductImportJob?> FindImportJobByFileAsync(
        Guid companyId,
        Guid fileAssetId,
        CancellationToken cancellationToken);

    Task AddImportJobAsync(ProductImportJob job, CancellationToken cancellationToken);

    Task<CompatibilityRule?> FindPublishedRuleAsync(
        Guid sourceProductId,
        Guid targetProductId,
        DateTimeOffset at,
        CancellationToken cancellationToken);

    Task AddCompatibilityRuleAsync(CompatibilityRule rule, CancellationToken cancellationToken);

    Task AddCompatibilityAsync(ProductCompatibility compatibility, CancellationToken cancellationToken);

    Task AddProductAsync(Product product, CancellationToken cancellationToken);

    Task AddVariantAsync(ProductVariant variant, CancellationToken cancellationToken);

    Task AddMediaAsync(ProductMedia media, CancellationToken cancellationToken);

    Task AddBrandAsync(Brand brand, CancellationToken cancellationToken);

    Task AddCategoryAsync(Category category, CancellationToken cancellationToken);

    void AddAudit(AuditLog entry);

    void AddNotification(Notification notification);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Configuration for the import pipeline. Limits are configuration, never literals.</summary>
public interface ICatalogSettings
{
    int ImportMaxRows { get; }

    TimeSpan ImportPreviewLifetime { get; }
}
