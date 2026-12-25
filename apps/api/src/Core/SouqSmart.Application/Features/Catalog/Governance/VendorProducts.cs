using System.Globalization;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Application.Features.Catalog.Offers;

namespace SouqSmart.Application.Features.Catalog.Governance;

public sealed record VendorVariantInput(
    string Sku,
    string? Barcode,
    string? NameAr,
    string? NameEn,
    bool IsDefault,
    IReadOnlyDictionary<string, string>? Attributes,
    decimal? Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? InitialQuantity);

public sealed record VendorMediaInput(Guid FileAssetId, string? AltAr, string? AltEn, bool IsPrimary);

/// <summary>
/// An offer the vendor sets together with the product. The variant is known at create time from
/// the variant row, and at update time from the body; `null` means the default variant.
/// </summary>
public sealed record VendorOfferWrite(
    Guid? VariantId,
    decimal? Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? InitialQuantity);

internal static class VendorProductMapping
{
    public static VendorProductDto ToVendorDto(this GovernedProductRow row, int offerCount = 0) => new(
        row.Product.Id,
        row.Product.Slug,
        row.Product.Status.ToString(),
        row.LatestReview?.Status.ToString() ?? "None",
        row.Product.NameAr,
        row.Product.NameEn,
        row.Brand?.ToRef(),
        row.Category.ToRef(),
        row.VariantCount,
        offerCount,
        row.PrimaryImage?.ToDto(),
        row.Product.UpdatedAt ?? row.Product.CreatedAt,
        row.Product.PublishedAt,
        GovernanceSupport.ReasonEn(row.Product.Status == ProductStatus.Rejected ? row.LatestReview?.ReviewNotes : null),
        row.LatestReview?.Status == ProductReviewRequestStatus.Pending);

    public static AdminProductDto ToAdminDto(this GovernedProductRow row, string[] changesSummary) => new(
        row.Product.Id,
        row.Product.NameAr,
        row.Product.NameEn,
        row.Skus,
        row.Brand?.ToRef(),
        row.Category.ToRef(),
        row.CompanyNameEn is null || row.Product.SubmittedByCompanyId is not { } companyId
            ? null
            : new AdminCompanyRefDto(companyId, row.CompanyNameEn),
        row.Product.Status.ToString(),
        row.LatestReview?.Status.ToString(),
        row.LatestReview?.Revision,
        row.LatestReview?.CreatedAt,
        SlaDueAt: null,
        row.PrimaryImage is not null,
        HasBilingualContent:
            !string.IsNullOrWhiteSpace(row.Product.NameAr)
            && !string.IsNullOrWhiteSpace(row.Product.NameEn)
            && !string.IsNullOrWhiteSpace(row.Product.ShortDescriptionAr)
            && !string.IsNullOrWhiteSpace(row.Product.ShortDescriptionEn)
            && !string.IsNullOrWhiteSpace(row.Product.DescriptionAr)
            && !string.IsNullOrWhiteSpace(row.Product.DescriptionEn),
        changesSummary,
        GovernanceSupport.ReasonEn(row.LatestReview?.ReviewNotes));
}

/// <summary>`GET /vendor/products`. "Own" means this company submitted the shared product row.</summary>
public sealed record ListVendorProductsQuery(
    string[] Statuses,
    string[] ReviewStatuses,
    Guid? CategoryId,
    Guid? BrandId,
    string? Q,
    string Sort,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<VendorProductDto>>
{
    public string Permission => Permissions.VendorCatalogRead;
}

public sealed class ListVendorProductsValidator : AbstractValidator<ListVendorProductsQuery>
{
    private static readonly string[] Sorts = ["updatedAt", "createdAt", "name", "status"];

    public ListVendorProductsValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Sort).Must(value => Sorts.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("sort must be updatedAt, createdAt, name or status.");
        RuleForEach(x => x.Statuses).Must(value => Enum.TryParse<ProductStatus>(value, true, out _))
            .WithMessage("status is not a product status.");
        RuleForEach(x => x.ReviewStatuses).Must(value => Enum.TryParse<ProductReviewRequestStatus>(value, true, out _))
            .WithMessage("reviewStatus is not a review status.");
    }
}

public sealed class ListVendorProductsHandler(
    ICatalogGovernanceStore store,
    IOffersStore offers,
    ICallerContextAccessor callerAccessor,
    ICompanyStore companies) : IRequestHandler<ListVendorProductsQuery, PaginatedResponse<VendorProductDto>>
{
    public async Task<PaginatedResponse<VendorProductDto>> Handle(
        ListVendorProductsQuery request,
        CancellationToken cancellationToken)
    {
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, forWriting: false);

        var (items, total) = await store.ListVendorProductsAsync(
            new VendorProductFilter(
                company.Id,
                request.Statuses,
                request.ReviewStatuses,
                request.CategoryId,
                request.BrandId,
                request.Q,
                request.Sort.ToLowerInvariant() == "createdat" ? "createdAt"
                    : request.Sort.ToLowerInvariant() == "updatedat" ? "updatedAt"
                    : request.Sort.ToLowerInvariant(),
                request.PageIndex,
                request.PageSize),
            cancellationToken);

        // The count is this company's own offers, read in one query for the whole page.
        var counts = await offers.CountCompanyOffersAsync(
            company.Id, items.Select(row => row.Product.Id).ToArray(), cancellationToken);

        return new PaginatedResponse<VendorProductDto>(
            request.PageIndex,
            request.PageSize,
            total,
            items.Select(row => row.ToVendorDto(counts.GetValueOrDefault(row.Product.Id))).ToArray());
    }
}

/// <summary>
/// `POST /vendor/products`. The product is always created `Draft`; only a review can publish it.
/// A variant that carries a price also writes its offer and opening stock in the same transaction
/// (S5), so the price is never dropped and never lands without its stock.
/// </summary>
public sealed record CreateVendorProductCommand(
    string NameAr,
    string NameEn,
    string? ShortDescriptionAr,
    string? ShortDescriptionEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? BrandId,
    Guid CategoryId,
    VendorVariantInput[] Variants,
    VendorMediaInput[] Media,
    bool SubmitForReview) : IRequirePermission, IRequest<VendorProductDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class CreateVendorProductValidator : AbstractValidator<CreateVendorProductCommand>
{
    public CreateVendorProductValidator()
    {
        RuleFor(x => x.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ShortDescriptionAr).MaximumLength(500);
        RuleFor(x => x.ShortDescriptionEn).MaximumLength(500);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Variants).NotNull().Must(variants => variants.Length is >= 1 and <= 50)
            .WithMessage("a product needs 1 to 50 variants.");
        RuleFor(x => x.Variants).Must(variants => variants.Count(variant => variant.IsDefault) == 1)
            .When(x => x.Variants is { Length: > 0 })
            .WithMessage("exactly one variant must be the default.");
        RuleFor(x => x.Media).NotNull().Must(media => media.Length is >= 1 and <= 10)
            .WithMessage("a product needs 1 to 10 media rows.");
        RuleFor(x => x.Media).Must(media => media.Count(item => item.IsPrimary) == 1)
            .When(x => x.Media is { Length: > 0 })
            .WithMessage("exactly one media row must be primary.");
        RuleForEach(x => x.Variants).ChildRules(variant =>
        {
            variant.RuleFor(x => x.Sku).NotEmpty().MaximumLength(64);
            variant.RuleFor(x => x.Barcode).MaximumLength(64);
        });
    }
}

public sealed class CreateVendorProductHandler(
    ICatalogGovernanceStore store,
    ICatalogStore catalog,
    IOffersStore offers,
    ICompanyStore companies,
    IFileAssetStore files,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<CreateVendorProductCommand, VendorProductDto>
{
    public async Task<VendorProductDto> Handle(
        CreateVendorProductCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, forWriting: true);
        var now = clock.UtcNow;

        var category = await RequireVisibleCategoryAsync(catalog, request.CategoryId, cancellationToken);

        if (request.BrandId is { } brandId
            && await catalog.FindBrandAsync(brandId.ToString(), cancellationToken) is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        await VendorProductRules.ValidateVariantSkusAsync(store, request.Variants, cancellationToken);
        await VendorProductRules.ValidateAttributesAsync(catalog, category.Id, request.Variants, cancellationToken);
        await VendorProductRules.ValidateMediaAsync(files, caller.UserId, request.Media, cancellationToken);

        var slug = await GovernanceSupport.UniqueSlugAsync(store, request.NameEn, "product", cancellationToken);

        var product = Product.Create(
            slug,
            request.NameAr,
            request.NameEn,
            request.ShortDescriptionAr,
            request.ShortDescriptionEn,
            request.DescriptionAr,
            request.DescriptionEn,
            request.BrandId,
            category.Id,
            company.Id,
            now);

        await store.AddProductAsync(product, cancellationToken);

        var written = await VendorProductRules.AddVariantsAsync(
            store, product.Id, request.Variants, now, cancellationToken);
        await VendorProductRules.AddMediaAsync(store, product.Id, request.Media, now, cancellationToken);

        // The offer and its opening stock are part of the same SaveChanges as the product, so a
        // failure leaves no half-written product behind. A new product is not published yet, so its
        // offers start as drafts.
        await VendorProductRules.WriteOffersAsync(
            offers,
            product.Id,
            company.Id,
            written
                .Where(pair => pair.Input.Price is not null)
                .Select(pair => new VendorOfferWrite(
                    pair.Variant.Id,
                    pair.Input.Price,
                    pair.Input.CompareAtPrice,
                    pair.Input.MinOrderQuantity,
                    pair.Input.InitialQuantity))
                .ToArray(),
            publish: false,
            actorUserId: caller.UserId,
            now,
            cancellationToken);

        if (request.SubmitForReview)
        {
            var snapshot = ProductReviewSnapshot.Of(product);
            await store.AddReviewAsync(
                ProductReviewRequest.Submit(
                    product.Id,
                    caller.UserId,
                    company.Id,
                    revision: 1,
                    snapshot.ToJson(),
                    snapshot.Hash(),
                    now),
                cancellationToken);
        }

        store.AddAudit(AuditLog.Record("VendorProductCreated", nameof(Product), product.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        var created = await store.FindVendorProductAsync(company.Id, product.Id, cancellationToken)
            ?? throw new NotFoundException();

        var createdCount = (await offers.CountCompanyOffersAsync(company.Id, [product.Id], cancellationToken))
            .GetValueOrDefault(product.Id);

        return created.ToVendorDto(createdCount);
    }

    internal static async Task<Category> RequireVisibleCategoryAsync(
        ICatalogStore catalog,
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var category = await catalog.FindCategoryAsync(categoryId.ToString(), cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.ValidationError);

        // INV-08: a hidden branch is not a legal target, even by direct id.
        var visible = CatalogCategories.Visible(await catalog.ListCategoriesAsync(cancellationToken));

        return visible.ContainsKey(category.Id)
            ? category
            : throw new BusinessRuleException(ErrorCodes.ValidationError);
    }
}

/// <summary>
/// `PATCH /vendor/products/:id`. Shared fields of a `Published` product need `submitForReview`
/// and wait for an approval; a `Draft` is edited directly (INV-15, contract §"Update product").
/// </summary>
public sealed record UpdateVendorProductCommand(
    Guid ProductId,
    string? NameAr,
    string? NameEn,
    string? ShortDescriptionAr,
    string? ShortDescriptionEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? BrandId,
    Guid? CategoryId,
    bool SubmitForReview,
    IReadOnlyList<VendorOfferWrite>? Offers = null) : IRequirePermission, IRequest<VendorProductDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class UpdateVendorProductValidator : AbstractValidator<UpdateVendorProductCommand>
{
    public UpdateVendorProductValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        When(x => x.NameAr is not null, () => RuleFor(x => x.NameAr!).NotEmpty().MaximumLength(200));
        When(x => x.NameEn is not null, () => RuleFor(x => x.NameEn!).NotEmpty().MaximumLength(200));
        When(x => x.ShortDescriptionAr is not null, () => RuleFor(x => x.ShortDescriptionAr!).MaximumLength(500));
        When(x => x.ShortDescriptionEn is not null, () => RuleFor(x => x.ShortDescriptionEn!).MaximumLength(500));
    }
}

public sealed class UpdateVendorProductHandler(
    ICatalogGovernanceStore store,
    ICatalogStore catalog,
    IOffersStore offers,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<UpdateVendorProductCommand, VendorProductDto>
{
    public async Task<VendorProductDto> Handle(
        UpdateVendorProductCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, forWriting: true);
        var now = clock.UtcNow;

        var row = await store.FindVendorProductAsync(company.Id, request.ProductId, cancellationToken)
            ?? throw new NotFoundException();

        var product = row.Product;

        if (product.ArchivedAt is not null)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var open = await store.FindOpenReviewAsync(product.Id, cancellationToken);

        if (open is not null)
        {
            // A pending revision is immutable: resubmitting would review a moving target.
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }

        if (request.CategoryId is { } categoryId)
        {
            await CreateVendorProductHandler.RequireVisibleCategoryAsync(catalog, categoryId, cancellationToken);
        }

        if (request.BrandId is { } brandId
            && await catalog.FindBrandAsync(brandId.ToString(), cancellationToken) is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var snapshot = ProductReviewSnapshot.Merged(
            product,
            request.NameAr,
            request.NameEn,
            request.ShortDescriptionAr,
            request.ShortDescriptionEn,
            request.DescriptionAr,
            request.DescriptionEn,
            request.BrandId,
            request.CategoryId);

        // A request that changes nothing is a no-op, unless it asks for review: a rejected draft
        // that was edited in an earlier request must still be submittable (persistence audit part 4).
        if (snapshot.ChangedFields(product).Length == 0 && !request.SubmitForReview)
        {
            return row.ToVendorDto();
        }

        if (product.Status == ProductStatus.Published && !request.SubmitForReview)
        {
            throw new BusinessRuleException(ErrorCodes.ReviewRequired);
        }

        if (product.Status is ProductStatus.Published or ProductStatus.PendingReview && !request.SubmitForReview)
        {
            throw new BusinessRuleException(ErrorCodes.ReviewRequired);
        }

        if (request.SubmitForReview)
        {
            if (product.Status == ProductStatus.Draft)
            {
                // A draft is the vendor's own workspace (INV-15). The submitted content IS the live
                // row, so the edit is applied here and the review snapshot equals the row the
                // reviewer will see; the approval compares the two hashes.
                product.ApplySharedFields(
                    snapshot.NameAr!,
                    snapshot.NameEn!,
                    snapshot.ShortDescriptionAr,
                    snapshot.ShortDescriptionEn,
                    snapshot.DescriptionAr,
                    snapshot.DescriptionEn,
                    snapshot.BrandId,
                    snapshot.CategoryId,
                    now);

                snapshot = ProductReviewSnapshot.Of(product);
            }

            var revision = await store.CountReviewsAsync(product.Id, cancellationToken) + 1;

            await store.AddReviewAsync(
                ProductReviewRequest.Submit(
                    product.Id,
                    caller.UserId,
                    company.Id,
                    revision,
                    snapshot.ToJson(),
                    snapshot.Hash(),
                    now),
                cancellationToken);

            store.AddAudit(
                AuditLog.Record("VendorProductRevisionSubmitted", nameof(Product), product.Id.ToString(), now, caller.UserId));
        }
        else
        {
            // A draft or rejected product is the vendor's own workspace.
            product.ApplySharedFields(
                snapshot.NameAr!,
                snapshot.NameEn!,
                snapshot.ShortDescriptionAr,
                snapshot.ShortDescriptionEn,
                snapshot.DescriptionAr,
                snapshot.DescriptionEn,
                snapshot.BrandId,
                snapshot.CategoryId,
                now);

            store.AddAudit(AuditLog.Record("VendorProductUpdated", nameof(Product), product.Id.ToString(), now, caller.UserId));
        }

        if (request.Offers is { Count: > 0 } writes)
        {
            // A top-level price belongs to the default variant.
            var variants = await catalog.ListVariantsAsync(product.Id, includeInactive: false, cancellationToken);
            var fallback = variants.FirstOrDefault(variant => variant.IsDefault) ?? variants.FirstOrDefault();

            var resolved = writes
                .Select(write => write.VariantId is null && fallback is not null
                    ? write with { VariantId = fallback.Id }
                    : write)
                .ToArray();

            await VendorProductRules.WriteOffersAsync(
                offers,
                product.Id,
                company.Id,
                resolved,
                publish: false,
                actorUserId: caller.UserId,
                now,
                cancellationToken);
        }

        await store.SaveChangesAsync(cancellationToken);

        var updated = await store.FindVendorProductAsync(company.Id, product.Id, cancellationToken)
            ?? throw new NotFoundException();

        var updatedCount = (await offers.CountCompanyOffersAsync(company.Id, [product.Id], cancellationToken))
            .GetValueOrDefault(product.Id);

        return updated.ToVendorDto(updatedCount);
    }
}

internal static class VendorProductRules
{
    public static async Task ValidateVariantSkusAsync(
        ICatalogGovernanceStore store,
        IReadOnlyList<VendorVariantInput> variants,
        CancellationToken cancellationToken)
    {
        var skus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var barcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var variant in variants)
        {
            if (!skus.Add(variant.Sku.Trim()))
            {
                throw new BusinessRuleException(ErrorCodes.SkuAlreadyExists);
            }

            if (await store.SkuExistsAsync(variant.Sku.Trim(), cancellationToken))
            {
                throw new BusinessRuleException(ErrorCodes.SkuAlreadyExists);
            }

            if (!string.IsNullOrWhiteSpace(variant.Barcode))
            {
                if (!barcodes.Add(variant.Barcode.Trim())
                    || await store.BarcodeExistsAsync(variant.Barcode.Trim(), cancellationToken))
                {
                    throw new BusinessRuleException(ErrorCodes.BarcodeAlreadyExists);
                }
            }
        }
    }

    /// <summary>Keys must be variant-axis attributes of the category, values must be known codes for enums.</summary>
    public static async Task ValidateAttributesAsync(
        ICatalogStore catalog,
        Guid categoryId,
        IReadOnlyList<VendorVariantInput> variants,
        CancellationToken cancellationToken)
    {
        var links = await catalog.ListCategoryAttributesAsync(categoryId, cancellationToken);
        var byCode = links
            .Where(link => link.Attribute.IsVariantAxis)
            .ToDictionary(link => link.Attribute.Code, link => link.Attribute, StringComparer.OrdinalIgnoreCase);

        if (variants.All(variant => variant.Attributes is null || variant.Attributes.Count == 0))
        {
            return;
        }

        var values = await catalog.ListAttributeValuesAsync(
            byCode.Values.Select(attribute => attribute.Id).ToArray(),
            cancellationToken);

        foreach (var (code, value) in variants.SelectMany(variant =>
                     (variant.Attributes ?? new Dictionary<string, string>())
                     .Select(pair => (pair.Key, pair.Value))))
        {
            if (!byCode.TryGetValue(code, out var attribute))
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }

            var trimmed = value.Trim();

            if (trimmed.Length == 0 || trimmed.Length > 150)
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }

            if (attribute.DataType == AttributeDataType.Enum
                && !values.Any(candidate => candidate.AttributeId == attribute.Id
                                            && string.Equals(candidate.Code, trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }

            if (attribute.DataType == AttributeDataType.Number
                && !decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }
        }
    }

    public static async Task ValidateMediaAsync(
        IFileAssetStore files,
        Guid callerUserId,
        IReadOnlyList<VendorMediaInput> media,
        CancellationToken cancellationToken)
    {
        foreach (var item in media)
        {
            if (await files.FindOwnedAsync(item.FileAssetId, callerUserId, cancellationToken) is null)
            {
                // A file id from the request is only accepted when the caller owns it.
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }
        }
    }

    /// <summary>The offers and their stock for one save. Price is required; stock defaults to zero.</summary>
    public static async Task WriteOffersAsync(
        IOffersStore offers,
        Guid productId,
        Guid companyId,
        IReadOnlyList<VendorOfferWrite> writes,
        bool publish,
        Guid? actorUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var write in writes)
        {
            if (write.VariantId is not { } variantId || write.Price is not { } price)
            {
                continue;
            }

            var existing = await offers.FindCompanyOfferForVariantAsync(companyId, variantId, cancellationToken);

            if (existing is not null)
            {
                existing.Update(
                    price,
                    write.CompareAtPrice,
                    write.MinOrderQuantity,
                    null,
                    null,
                    null,
                    null,
                    now);

                if (write.InitialQuantity is > 0
                    && await offers.FindInventoryByOfferAsync(existing.Id, cancellationToken) is { } inventory)
                {
                    // A later quantity is a receipt of more units, never a silent reset.
                    await offers.AddTransactionAsync(
                        inventory.RecordStock(
                            write.InitialQuantity.Value,
                            InventoryTransactionType.StockIn,
                            InventoryReason.Received,
                            "Vendor stock adjustment",
                            actorUserId,
                            now),
                        cancellationToken);
                }

                continue;
            }

            var offer = SellerOffer.Create(
                productId,
                variantId,
                companyId,
                price,
                write.CompareAtPrice,
                write.MinOrderQuantity ?? 1,
                null,
                null,
                null,
                publish,
                now);

            await offers.AddOfferAsync(offer, cancellationToken);

            var stock = Inventory.Create(
                offer.Id,
                companyId,
                variantId,
                write.InitialQuantity ?? 0,
                Inventory.DefaultLowStockThreshold,
                now);

            await offers.AddInventoryAsync(stock, cancellationToken);

            if (stock.QuantityOnHand > 0)
            {
                // The opening stock is already on the row: the ledger records it, it is not added twice.
                await offers.AddTransactionAsync(
                    InventoryTransaction.ForHold(
                        stock.Id,
                        offer.Id,
                        InventoryTransactionType.StockIn,
                        stock.QuantityOnHand,
                        stock.QuantityOnHand,
                        null,
                        now,
                        "Opening stock",
                        actorUserId),
                    cancellationToken);
            }
        }
    }

    public static async Task<IReadOnlyList<(VendorVariantInput Input, ProductVariant Variant)>> AddVariantsAsync(
        ICatalogGovernanceStore store,
        Guid productId,
        IReadOnlyList<VendorVariantInput> variants,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var written = new List<(VendorVariantInput Input, ProductVariant Variant)>();

        foreach (var variant in variants)
        {
            var row = ProductVariant.Create(
                    productId,
                    variant.Sku,
                    variant.NameAr ?? variant.NameEn ?? variant.Sku,
                    variant.NameEn ?? variant.NameAr ?? variant.Sku,
                    variant.Barcode,
                    variant.Attributes,
                    null,
                    null,
                    null,
                    null,
                    variant.IsDefault,
                    now);

            await store.AddVariantAsync(row, cancellationToken);
            written.Add((variant, row));
        }

        return written;
    }

    public static async Task AddMediaAsync(
        ICatalogGovernanceStore store,
        Guid productId,
        IReadOnlyList<VendorMediaInput> media,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var order = 0;

        foreach (var item in media)
        {
            await store.AddMediaAsync(
                ProductMedia.Create(
                    productId,
                    item.FileAssetId,
                    ProductMediaType.Image,
                    order++,
                    item.AltAr,
                    item.AltEn,
                    item.IsPrimary,
                    now),
                cancellationToken);
        }
    }
}
