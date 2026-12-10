using Attribute = SouqSmart.Domain.Entities.Attribute;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>The operators of `02-catalog-filtering.md` §3, with the default (`eq`) first.</summary>
public enum AttributeOperator
{
    Equal,
    NotEqual,
    In,
    GreaterOrEqual,
    LessOrEqual,
    GreaterThan,
    LessThan,
    IsTrue,
    IsFalse,
}

/// <summary>
/// One parsed `attr.<code>` predicate. Values are OR-ed inside one predicate; two predicates on
/// the same code are AND-ed (a range is two predicates).
/// </summary>
public sealed record AttributePredicate(
    string Code,
    AttributeOperator Operator,
    IReadOnlyList<string> Values);

/// <summary>The decoded keyset position: the sort it belongs to, its key, and the last product id.</summary>
public sealed record CatalogCursorPosition(string Sort, string SortKey, Guid Id);

/// <summary>
/// The one query object shared by `GET /products`, `GET /brands/:id/products`,
/// `GET /companies/:id/products` and `GET /search`, so the four routes cannot diverge.
/// </summary>
public sealed record CatalogQuery(
    string? Text,
    /// <summary>The category and its visible descendants; empty means no category filter.</summary>
    IReadOnlyCollection<Guid> CategoryIds,
    IReadOnlyCollection<Guid> BrandIds,
    Guid? CompanyId,
    IReadOnlyCollection<AttributePredicate> Attributes,
    string Sort,
    CatalogCursorPosition? Cursor,
    int Limit);

/// <summary>
/// The offer side of a product: the cheapest and dearest active price, how many sellers offer it,
/// and whether any offer can ship right now (a positive free quantity). Null when no eligible
/// offer exists, so a card with no offer keeps `priceFrom` empty instead of inventing a price.
/// </summary>
public sealed record OfferSummary(decimal PriceFrom, decimal PriceTo, int SellerCount, bool InStock);

/// <summary>The offer side of one variant: its cheapest active price and its free stock.</summary>
public sealed record VariantOfferSummary(decimal PriceFrom, int AvailableQuantity);

/// <summary>A product with the rows a card needs, loaded in one query.</summary>
public sealed record CatalogProductRow(
    Product Product,
    Brand? Brand,
    Category Category,
    ProductMedia? PrimaryImage,
    OfferSummary? Offers = null);

public sealed record BrandListFilter(
    string? Query,
    string? Letter,
    string Sort,
    int PageIndex,
    int PageSize);

/// <summary>A category's attribute together with its category link (the `isRequired` override).</summary>
public sealed record AttributeLink(Attribute Attribute, CategoryAttribute Link);

/// <summary>
/// Read port of the catalog cluster. It returns only rows the caller may see publicly; a
/// non-public product, brand or category is `null` so the route can answer `404`.
/// </summary>
public interface ICatalogStore
{
    /// <summary>One extra row is fetched to decide `HasMore`; the returned list is already cut.</summary>
    Task<(IReadOnlyList<CatalogProductRow> Items, bool HasMore)> ListProductsAsync(
        CatalogQuery query,
        CancellationToken cancellationToken);

    Task<int> CountProductsAsync(CatalogQuery query, CancellationToken cancellationToken);

    Task<CatalogProductRow?> FindPublishedProductAsync(string idOrSlug, CancellationToken cancellationToken);

    Task<IReadOnlyList<Product>> FindPublishedProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductVariant>> ListVariantsAsync(
        Guid productId,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductMedia>> ListMediaAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Active offers per product from approved, unpaused companies. A product with no eligible
    /// offer is absent from the result, never present with invented numbers.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, OfferSummary>> ListOfferSummariesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    /// <summary>Cheapest active price and free stock per variant of the given products.</summary>
    Task<IReadOnlyDictionary<Guid, VariantOfferSummary>> ListVariantOfferSummariesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    /// <summary>Every category row, any status: the application prunes hidden branches.</summary>
    Task<IReadOnlyList<Category>> ListCategoriesAsync(CancellationToken cancellationToken);

    Task<Category?> FindCategoryAsync(string idOrSlug, CancellationToken cancellationToken);

    Task<IReadOnlyList<Category>> ListCategoriesMatchingAsync(
        string searchText,
        int limit,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AttributeLink>> ListCategoryAttributesAsync(
        Guid categoryId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AttributeValue>> ListAttributeValuesAsync(
        IReadOnlyCollection<Guid> attributeIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AttributeValue>> FindAttributeValuesAsync(
        IReadOnlyCollection<Guid> valueIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Attribute>> ListAttributesAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken);

    /// <summary>The codes `attr.<code>` may use: filterable, active, and linked to the category (or to any category when none is given).</summary>
    Task<IReadOnlyList<Attribute>> ListFilterableAttributesAsync(
        Guid? categoryId,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, int>> CountPublishedProductsByCategoryAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, int>> CountPublishedProductsByBrandAsync(
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<Brand> Items, int TotalCount)> ListBrandsAsync(
        BrandListFilter filter,
        CancellationToken cancellationToken);

    Task<Brand?> FindBrandAsync(string idOrSlug, CancellationToken cancellationToken);

    Task<IReadOnlyList<Brand>> ListBrandsMatchingAsync(
        string searchText,
        int limit,
        CancellationToken cancellationToken);
}

