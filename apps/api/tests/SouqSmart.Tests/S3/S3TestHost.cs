using Attribute = SouqSmart.Domain.Entities.Attribute;
using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S3;

/// <summary>
/// In-memory catalogue port. It applies the same rules as the EF store (visibility, one variant
/// per filter set, the same sort orders and the same keyset position), so the HTTP tests exercise
/// the real handlers and the real filtering parser.
/// </summary>
public sealed class InMemoryCatalogStore : ICatalogStore
{
    /// <summary>
    /// The offers the snapshot host holds, so a price set through the API is visible to the public
    /// catalog reads. A null source means no offer exists yet, and the price surface stays empty.
    /// </summary>
    internal SouqSmart.Tests.S5.InMemoryOffersStore? OfferSource { get; set; }

    public Task<IReadOnlyDictionary<Guid, OfferSummary>> ListOfferSummariesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var offers = Sellable(productIds).ToList();

        var summaries = offers
            .GroupBy(offer => offer.ProductId)
            .ToDictionary(
                group => group.Key,
                group => new OfferSummary(
                    group.Min(offer => offer.Price),
                    group.Max(offer => offer.Price),
                    group.Select(offer => offer.CompanyId).Distinct().Count(),
                    group.Any(offer => FreeUnits(offer.Id) > 0)));

        return Task.FromResult<IReadOnlyDictionary<Guid, OfferSummary>>(summaries);
    }

    public Task<IReadOnlyDictionary<Guid, VariantOfferSummary>> ListVariantOfferSummariesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        var summaries = Sellable(productIds)
            .GroupBy(offer => offer.ProductVariantId)
            .ToDictionary(
                group => group.Key,
                group => new VariantOfferSummary(
                    group.Min(offer => offer.Price),
                    group.Sum(offer => Math.Max(0, FreeUnits(offer.Id)))));

        return Task.FromResult<IReadOnlyDictionary<Guid, VariantOfferSummary>>(summaries);
    }

    private IEnumerable<SellerOffer> Sellable(IReadOnlyCollection<Guid> productIds) =>
        OfferSource?.Offers.Where(offer => productIds.Contains(offer.ProductId)
                                           && offer.Status == OfferStatus.Active
                                           && offer.ArchivedAt is null) ?? [];

    private int FreeUnits(Guid offerId) =>
        OfferSource?.Inventories.FirstOrDefault(inventory => inventory.SellerOfferId == offerId) is { } inventory
            ? inventory.QuantityOnHand - inventory.QuantityReserved
            : 0;

    private decimal? PriceOf(Product product) =>
        Sellable([product.Id]).Select(offer => (decimal?)offer.Price).Min();

    public List<Product> Products { get; } = [];

    public List<ProductVariant> Variants { get; } = [];

    public List<ProductMedia> Media { get; } = [];

    public List<Brand> Brands { get; } = [];

    public List<Category> Categories { get; } = [];

    public List<Attribute> Attributes { get; } = [];

    public List<CategoryAttribute> Links { get; } = [];

    public List<AttributeValue> Values { get; } = [];

    public Task<(IReadOnlyList<CatalogProductRow> Items, bool HasMore)> ListProductsAsync(
        CatalogQuery query,
        CancellationToken cancellationToken)
    {
        var matching = Ordered(Filtered(query), query.Sort);

        if (query.Cursor is { } cursor)
        {
            matching = matching.Where(product => After(product, cursor));
        }

        var rows = matching.ToList();
        var hasMore = rows.Count > query.Limit;

        return Task.FromResult<(IReadOnlyList<CatalogProductRow>, bool)>(
            (Hydrate(rows.Take(query.Limit)), hasMore));
    }

    public Task<int> CountProductsAsync(CatalogQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Filtered(query).Count());

    public Task<CatalogProductRow?> FindPublishedProductAsync(string idOrSlug, CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        var product = Products.FirstOrDefault(candidate => candidate.IsPubliclyVisible
                                                           && VisibleCategory(candidate.CategoryId)
                                                           && (isId ? candidate.Id == id : candidate.Slug == slug));

        return Task.FromResult(product is null ? null : Hydrate([product]).Single());
    }

    public Task<IReadOnlyList<Product>> FindPublishedProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Product>>(Products
            .Where(product => product.IsPubliclyVisible && productIds.Contains(product.Id))
            .ToArray());

    public Task<IReadOnlyList<ProductVariant>> ListVariantsAsync(
        Guid productId,
        bool includeInactive,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductVariant>>(Variants
            .Where(variant => variant.ProductId == productId
                              && variant.ArchivedAt is null
                              && (includeInactive || variant.Status == ProductVariantStatus.Active))
            .OrderByDescending(variant => variant.IsDefault)
            .ThenBy(variant => variant.Sku, StringComparer.Ordinal)
            .ToArray());

    public Task<IReadOnlyList<ProductMedia>> ListMediaAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ProductMedia>>(Media
            .Where(item => productIds.Contains(item.ProductId) && item.ArchivedAt is null)
            .OrderByDescending(item => item.IsPrimary)
            .ThenBy(item => item.SortOrder)
            .ToArray());

    public Task<IReadOnlyList<Category>> ListCategoriesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Category>>(Categories
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.NameEn, StringComparer.Ordinal)
            .ToArray());

    public Task<Category?> FindCategoryAsync(string idOrSlug, CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        return Task.FromResult(Categories.FirstOrDefault(category =>
            isId ? category.Id == id : category.Slug == slug));
    }

    public Task<IReadOnlyList<Category>> ListCategoriesMatchingAsync(
        string searchText,
        int limit,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Category>>(Categories
            .Where(category => category.IsPubliclyVisible
                               && category.SearchText.Contains(searchText, StringComparison.Ordinal))
            .OrderBy(category => category.NameEn, StringComparer.Ordinal)
            .Take(limit)
            .ToArray());

    public Task<IReadOnlyList<AttributeLink>> ListCategoryAttributesAsync(
        Guid categoryId,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AttributeLink>>(Links
            .Where(link => link.CategoryId == categoryId)
            .Join(
                Attributes.Where(attribute => attribute.IsActive),
                link => link.AttributeId,
                attribute => attribute.Id,
                (link, attribute) => new AttributeLink(attribute, link))
            .ToArray());

    public Task<IReadOnlyList<AttributeValue>> ListAttributeValuesAsync(
        IReadOnlyCollection<Guid> attributeIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AttributeValue>>(Values
            .Where(value => attributeIds.Contains(value.AttributeId))
            .OrderBy(value => value.SortOrder)
            .ThenBy(value => value.Code, StringComparer.Ordinal)
            .ToArray());

    public Task<IReadOnlyList<AttributeValue>> FindAttributeValuesAsync(
        IReadOnlyCollection<Guid> valueIds,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AttributeValue>>(Values
            .Where(value => valueIds.Contains(value.Id))
            .ToArray());

    public Task<IReadOnlyList<Attribute>> ListAttributesAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Attribute>>(Attributes
            .Where(attribute => codes.Contains(attribute.Code))
            .ToArray());

    public Task<IReadOnlyList<Attribute>> ListFilterableAttributesAsync(
        Guid? categoryId,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Attribute>>(Attributes
            .Where(attribute => attribute.IsFilterable
                                && attribute.IsActive
                                && Links.Any(link => link.AttributeId == attribute.Id
                                                     && (categoryId is null || link.CategoryId == categoryId)))
            .OrderBy(attribute => attribute.SortOrder)
            .ThenBy(attribute => attribute.Code, StringComparer.Ordinal)
            .ToArray());

    public Task<IReadOnlyDictionary<Guid, int>> CountPublishedProductsByCategoryAsync(
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(Products
            .Where(product => product.IsPubliclyVisible && VisibleCategory(product.CategoryId))
            .GroupBy(product => product.CategoryId)
            .ToDictionary(group => group.Key, group => group.Count()));

    public Task<IReadOnlyDictionary<Guid, int>> CountPublishedProductsByBrandAsync(
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(Products
            .Where(product => product.IsPubliclyVisible && product.BrandId is not null && VisibleCategory(product.CategoryId))
            .GroupBy(product => product.BrandId!.Value)
            .ToDictionary(group => group.Key, group => group.Count()));

    public Task<(IReadOnlyList<Brand> Items, int TotalCount)> ListBrandsAsync(
        BrandListFilter filter,
        CancellationToken cancellationToken)
    {
        var query = Brands.Where(brand => brand.IsPubliclyVisible);

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = SearchText.Normalize(filter.Query);
            query = query.Where(brand => brand.SearchText.Contains(term, StringComparison.Ordinal));
        }

        if (!string.IsNullOrWhiteSpace(filter.Letter))
        {
            var letter = filter.Letter.Trim().ToLowerInvariant();
            query = query.Where(brand => brand.NameEn.ToLowerInvariant().StartsWith(letter, StringComparison.Ordinal)
                                         || brand.NameAr.ToLowerInvariant().StartsWith(letter, StringComparison.Ordinal));
        }

        query = filter.Sort switch
        {
            "newest" => query.OrderByDescending(brand => brand.CreatedAt).ThenBy(brand => brand.Id),
            "productcount" => query
                .OrderByDescending(brand => Products.Count(product => product.BrandId == brand.Id
                                                                      && product.IsPubliclyVisible))
                .ThenBy(brand => brand.NameEn, StringComparer.Ordinal)
                .ThenBy(brand => brand.Id),
            _ => query.OrderBy(brand => brand.NameEn, StringComparer.Ordinal).ThenBy(brand => brand.Id),
        };

        var matching = query.ToArray();
        var page = matching.Skip((filter.PageIndex - 1) * filter.PageSize).Take(filter.PageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<Brand>, int)>((page, matching.Length));
    }

    public Task<Brand?> FindBrandAsync(string idOrSlug, CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        return Task.FromResult(Brands.FirstOrDefault(brand =>
            brand.IsPubliclyVisible && (isId ? brand.Id == id : brand.Slug == slug)));
    }

    public Task<IReadOnlyList<Brand>> ListBrandsMatchingAsync(
        string searchText,
        int limit,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Brand>>(Brands
            .Where(brand => brand.IsPubliclyVisible
                            && brand.SearchText.Contains(searchText, StringComparison.Ordinal))
            .OrderBy(brand => brand.NameEn, StringComparer.Ordinal)
            .Take(limit)
            .ToArray());

    private IEnumerable<Product> Filtered(CatalogQuery query)
    {
        var products = Products.Where(product => product.IsPubliclyVisible && VisibleCategory(product.CategoryId));

        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            var term = query.Text;
            products = products.Where(product => product.SearchText.Contains(term, StringComparison.Ordinal));
        }

        if (query.CategoryIds.Count > 0)
        {
            products = products.Where(product => query.CategoryIds.Contains(product.CategoryId));
        }

        if (query.BrandIds.Count > 0)
        {
            products = products.Where(product => product.BrandId is { } brandId && query.BrandIds.Contains(brandId));
        }

        if (query.CompanyId is { } companyId)
        {
            products = products.Where(product => product.SubmittedByCompanyId == companyId);
        }

        if (query.Attributes.Count > 0)
        {
            products = products.Where(product => Variants.Any(variant =>
                variant.ProductId == product.Id
                && variant.IsPubliclyVisible
                && CatalogFiltering.MatchesVariant(variant.Attributes, query.Attributes.ToArray())));
        }

        return products;
    }

    private IEnumerable<Product> Ordered(IEnumerable<Product> products, string sort) => sort switch
    {
        // A product with no offer has no price and sorts last, as the EF store does.
        "price_asc" => products
            .OrderBy(product => PriceOf(product) == null ? 1 : 0)
            .ThenBy(PriceOf)
            .ThenBy(product => product.Id),
        "price_desc" => products
            .OrderBy(product => PriceOf(product) == null ? 1 : 0)
            .ThenByDescending(PriceOf)
            .ThenBy(product => product.Id),
        "newest" or "relevance" => products
            .OrderByDescending(product => product.PublishedAt)
            .ThenByDescending(product => product.Id),
        "rating" => products
            .OrderByDescending(product => product.RatingAverage)
            .ThenByDescending(product => product.RatingCount)
            .ThenByDescending(product => product.Id),
        "name" => products.OrderBy(product => product.NameEn, StringComparer.Ordinal).ThenBy(product => product.Id),
        _ => products.OrderBy(product => product.Id),
    };

    /// <summary>True when the product comes after the cursor in the same order <see cref="Ordered"/> uses.</summary>
    private bool After(Product product, CatalogCursorPosition cursor)
    {
        switch (cursor.Sort)
        {
            case "price_asc":
            case "price_desc":
            {
                var current = PriceOf(product);

                if (cursor.SortKey == "none")
                {
                    return current is null && product.Id.CompareTo(cursor.Id) > 0;
                }

                var price = decimal.Parse(cursor.SortKey, NumberStyles.Number, CultureInfo.InvariantCulture);

                if (current is null)
                {
                    return true;
                }

                return cursor.Sort == "price_desc"
                    ? current < price || (current == price && product.Id.CompareTo(cursor.Id) > 0)
                    : current > price || (current == price && product.Id.CompareTo(cursor.Id) > 0);
            }

            case "newest":
            case "relevance":
            {
                var time = DateTimeOffset.Parse(cursor.SortKey, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                return product.PublishedAt < time
                       || (product.PublishedAt == time && product.Id.CompareTo(cursor.Id) < 0);
            }

            case "rating":
            {
                var parts = cursor.SortKey.Split('|');
                var average = decimal.Parse(parts[0], NumberStyles.Number, CultureInfo.InvariantCulture);
                var count = int.Parse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture);

                return product.RatingAverage < average
                       || (product.RatingAverage == average && product.RatingCount < count)
                       || (product.RatingAverage == average
                           && product.RatingCount == count
                           && product.Id.CompareTo(cursor.Id) < 0);
            }

            case "name":
                return string.CompareOrdinal(product.NameEn, cursor.SortKey) > 0
                       || (product.NameEn == cursor.SortKey && product.Id.CompareTo(cursor.Id) > 0);

            default:
                return product.Id.CompareTo(cursor.Id) > 0;
        }
    }

    private IReadOnlyList<CatalogProductRow> Hydrate(IEnumerable<Product> products) =>
        products.Select(product => new CatalogProductRow(
                product,
                product.BrandId is { } brandId
                    ? Brands.FirstOrDefault(brand => brand.Id == brandId)
                    : null,
                Categories.Single(category => category.Id == product.CategoryId),
                Media.FirstOrDefault(media => media.ProductId == product.Id
                                              && media.IsPrimary
                                              && media.ArchivedAt is null),
                ListOfferSummariesAsync([product.Id], default).Result.GetValueOrDefault(product.Id)))
            .ToArray();

    /// <summary>INV-08: the node and every ancestor must be active and not archived.</summary>
    private bool VisibleCategory(Guid categoryId)
    {
        var seen = new HashSet<Guid>();
        var pending = categoryId;

        while (true)
        {
            if (!seen.Add(pending))
            {
                return false;
            }

            var category = Categories.FirstOrDefault(candidate => candidate.Id == pending);

            if (category is null || !category.IsPubliclyVisible)
            {
                return false;
            }

            if (category.ParentId is not { } parentId)
            {
                return true;
            }

            pending = parentId;
        }
    }
}

/// <summary>The ids of the standard S3 fixture: two visible products, one hidden and one draft.</summary>
public sealed record CatalogSeed(
    Guid Phones,
    Guid HiddenChild,
    Guid Apple,
    Guid Iphone,
    Guid Galaxy,
    Guid HiddenPhone,
    Guid DraftPhone,
    Guid HiddenRoot);

/// <summary>The S2 host plus the in-memory catalogue and a seeding helper.</summary>
public class S3TestHost : S2TestHost
{
    public InMemoryCatalogStore Catalog { get; } = new();

    private SouqSmart.Tests.S5.InMemoryOffersStore? _offers;

    public SouqSmart.Tests.S5.InMemoryOffersStore Offers
    {
        get
        {
            if (_offers is null)
            {
                _offers = new(
                    Catalog,
                    companyId => Companies.Companies.FirstOrDefault(company => company.Id == companyId));

                // The public catalog reads the same offers the vendor routes write.
                Catalog.OfferSource = _offers;
            }

            return _offers;
        }
    }

    private SouqSmart.Tests.S5.InMemoryStockStore? _stock;

    public SouqSmart.Tests.S5.InMemoryStockStore Stock => _stock ??= new(Offers);

    public DateTimeOffset Now => Clock.UtcNow;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ICatalogStore>(Catalog);
            services.AddSingleton<IOffersStore>(Offers);
            services.AddSingleton<IStockStore>(Stock);
        });
    }

    public Category SeedCategory(string slug, string nameEn, Guid? parentId = null, int sortOrder = 0)
    {
        var category = Category.Create(parentId, slug, $"{nameEn} عربي", nameEn, null, null, null, sortOrder, Now);
        Catalog.Categories.Add(category);

        return category;
    }

    public Brand SeedBrand(string slug, string nameEn, bool verified = false)
    {
        var brand = Brand.Create(slug, $"{nameEn} عربي", nameEn, null, null, null, verified, Now);
        Catalog.Brands.Add(brand);

        return brand;
    }

    public Attribute SeedAttribute(
        string code,
        string nameEn,
        AttributeDataType dataType,
        bool filterable,
        Guid categoryId,
        params string[] values)
    {
        var attribute = Attribute.Create(code, $"{nameEn} عربي", nameEn, dataType, null, filterable, false, true, 0, Now);
        Catalog.Attributes.Add(attribute);
        Catalog.Links.Add(CategoryAttribute.Link(categoryId, attribute.Id, false, 0, Now));

        var order = 0;

        foreach (var value in values)
        {
            Catalog.Values.Add(AttributeValue.Create(attribute.Id, value, $"{value} عربي", value, order++, Now));
        }

        return attribute;
    }

    public CatalogSeed SeedCatalog()
    {
        var electronics = SeedCategory("electronics", "Electronics", sortOrder: 1);
        var phones = SeedCategory("phones", "Phones", electronics.Id, sortOrder: 1);
        var hidden = SeedCategory("hidden", "Hidden", sortOrder: 2);
        var hiddenChild = SeedCategory("hidden-child", "Hidden child", hidden.Id, sortOrder: 1);
        hidden.Deactivate(Now);

        var apple = SeedBrand("apple", "Apple", verified: true);
        var retired = SeedBrand("retired", "Retired");
        retired.Archive(Now);

        SeedAttribute("color", "Color", AttributeDataType.Enum, true, phones.Id, "red", "blue");
        SeedAttribute("storage", "Storage", AttributeDataType.Number, true, phones.Id);
        SeedAttribute("material", "Material", AttributeDataType.Text, false, phones.Id);

        var iphone = SeedProduct(
            "iphone-15", phones.Id, apple.Id, publishedAt: Now.AddHours(-1), nameEn: "iPhone 15",
            attributes: new Dictionary<string, string> { ["color"] = "red", ["storage"] = "128" },
            sku: "IPHONE-15");

        Catalog.Variants.Add(ProductVariant.Create(
            iphone.Id, "IPHONE-15-256", "iPhone 15 256", "iPhone 15 256", null,
            new Dictionary<string, string> { ["color"] = "blue", ["storage"] = "256" },
            null, null, null, null, false, Now));

        var galaxy = SeedProduct(
            "galaxy-s24", phones.Id, publishedAt: Now.AddHours(-2), nameEn: "Galaxy S24",
            attributes: new Dictionary<string, string> { ["color"] = "blue", ["storage"] = "256" },
            sku: "GALAXY");

        var hiddenPhone = SeedProduct(
            "hidden-phone", hiddenChild.Id, publishedAt: Now.AddHours(-3), nameEn: "Hidden phone",
            sku: "HIDDEN");

        var draft = Product.Create(
            "draft-phone", "درافت عربي", "Draft phone", "قصير", "Short", "كامل", "Full",
            null, phones.Id, null, Now);
        Catalog.Products.Add(draft);

        return new CatalogSeed(phones.Id, hiddenChild.Id, apple.Id, iphone.Id, galaxy.Id, hiddenPhone.Id, draft.Id, hidden.Id);
    }

    /// <summary>A published product with one default variant and one primary image.</summary>
    public Product SeedProduct(
        string slug,
        Guid categoryId,
        Guid? brandId = null,
        Guid? companyId = null,
        DateTimeOffset? publishedAt = null,
        string nameEn = "Seed phone",
        Dictionary<string, string>? attributes = null,
        string sku = "SKU-1")
    {
        var product = Product.Create(
            slug,
            $"{nameEn} عربي",
            nameEn,
            "وصف قصير",
            "Short description",
            "وصف كامل",
            "Full description",
            brandId,
            categoryId,
            companyId,
            Now);

        var generatedSku = $"{sku}-{product.Id:N}";
        var variant = ProductVariant.Create(
            product.Id, generatedSku[..Math.Min(40, generatedSku.Length)], $"{nameEn} عربي", nameEn, null,
            attributes ?? new Dictionary<string, string>(), null, null, null, null, true, Now);

        var media = ProductMedia.Create(
            product.Id, Guid.NewGuid(), ProductMediaType.Image, 0, null, null, true, Now);

        // `Publish` records the supplied instant as `publishedAt`, which is how a test controls
        // the `newest` order without a clock trick.
        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, publishedAt ?? Now);

        Catalog.Products.Add(product);
        Catalog.Variants.Add(variant);
        Catalog.Media.Add(media);

        return product;
    }
}
