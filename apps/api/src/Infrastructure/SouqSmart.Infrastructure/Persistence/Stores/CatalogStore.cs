using Attribute = SouqSmart.Domain.Entities.Attribute;
using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// EF implementation of the public catalog read port. It only returns rows a visitor may see:
/// published, non-archived products in a visible category, active brands, and active attributes.
/// A hidden row is not an error here — the handler turns a missing row into `404`.
/// </summary>
public sealed class CatalogStore(SouqSmartDbContext db) : ICatalogStore
{
    public async Task<(IReadOnlyList<CatalogProductRow> Items, bool HasMore)> ListProductsAsync(
        CatalogQuery query,
        CancellationToken cancellationToken)
    {
        var filtered = await FilterAsync(query, cancellationToken);

        if (CatalogFiltering.IsPriceSort(query.Sort))
        {
            var priced = Priced(filtered);

            if (query.Cursor is { } cursor)
            {
                priced = ApplyPriceKeyset(priced, cursor);
            }

            // A product with no eligible offer has no price and sorts last, in both directions.
            var ordered = query.Sort == "price_asc"
                ? priced.OrderBy(row => row.Price == null).ThenBy(row => row.Price).ThenBy(row => row.Product.Id)
                : priced.OrderBy(row => row.Price == null).ThenByDescending(row => row.Price).ThenBy(row => row.Product.Id);

            var pricedRows = await ordered.Take(query.Limit + 1).ToListAsync(cancellationToken);
            var more = pricedRows.Count > query.Limit;

            if (more)
            {
                pricedRows.RemoveAt(pricedRows.Count - 1);
            }

            return (await HydrateAsync(pricedRows.Select(row => row.Product).ToArray(), cancellationToken), more);
        }

        var products = await Ordered(filtered, query.Sort)
            .Take(query.Limit + 1)
            .ToListAsync(cancellationToken);

        var hasMore = products.Count > query.Limit;

        if (hasMore)
        {
            products.RemoveAt(products.Count - 1);
        }

        return (await HydrateAsync(products, cancellationToken), hasMore);
    }

    /// <summary>
    /// The cheapest active offer price per product, from approved, unpaused companies. It is one
    /// joined query, so the price sort and the card price cannot disagree, and no per-row query runs.
    /// </summary>
    private IQueryable<PricedProduct> Priced(IQueryable<Product> query)
    {
        var cheapest = EligibleOffers()
            .GroupBy(offer => offer.ProductId)
            .Select(group => new { ProductId = group.Key, Price = group.Min(offer => offer.Price) });

        return from product in query
               join price in cheapest on product.Id equals price.ProductId into joined
               from price in joined.DefaultIfEmpty()
               select new PricedProduct(product, price == null ? null : (decimal?)price.Price);
    }

    /// <summary>The keyset of the price sorts; its direction must match the ordering above.</summary>
    private static IQueryable<PricedProduct> ApplyPriceKeyset(
        IQueryable<PricedProduct> query,
        CatalogCursorPosition cursor)
    {
        if (cursor.SortKey == "none")
        {
            // Everything left is priceless, so only the id tie-break can advance.
            return query.Where(row => row.Price == null
                                      && CatalogFunctions.UuidAfter(cursor.Id, row.Product.Id));
        }

        var price = decimal.Parse(cursor.SortKey, NumberStyles.Number, CultureInfo.InvariantCulture);

        return cursor.Sort == "price_desc"
            ? query.Where(row => row.Price == null
                                 || row.Price < price
                                 || (row.Price == price && CatalogFunctions.UuidAfter(cursor.Id, row.Product.Id)))
            : query.Where(row => row.Price == null
                                 || row.Price > price
                                 || (row.Price == price && CatalogFunctions.UuidAfter(cursor.Id, row.Product.Id)));
    }

    private sealed record PricedProduct(Product Product, decimal? Price);

    /// <summary>Offers a shopper may buy: active, not archived, approved company, buyable variant.</summary>
    private IQueryable<SellerOffer> EligibleOffers() =>
        db.SellerOffers.AsNoTracking()
            .Where(offer => offer.Status == OfferStatus.Active
                            && offer.ArchivedAt == null
                            && db.Companies.Any(company => company.Id == offer.CompanyId
                                                          && company.Status == CompanyStatus.Approved
                                                          && !company.SellingPaused)
                            && db.ProductVariants.Any(variant => variant.Id == offer.ProductVariantId
                                                                 && variant.Status == ProductVariantStatus.Active
                                                                 && variant.ArchivedAt == null));

    public async Task<int> CountProductsAsync(CatalogQuery query, CancellationToken cancellationToken) =>
        await (await FilterAsync(query, cancellationToken)).CountAsync(cancellationToken);

    public async Task<CatalogProductRow?> FindPublishedProductAsync(
        string idOrSlug,
        CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        var product = await Published()
            .FirstOrDefaultAsync(item => isId ? item.Id == id : item.Slug == slug, cancellationToken);

        return product is null
            ? null
            : (await HydrateAsync([product], cancellationToken)).Single();
    }

    public async Task<IReadOnlyList<Product>> FindPublishedProductsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        await Published()
            .Where(product => productIds.Contains(product.Id))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProductVariant>> ListVariantsAsync(
        Guid productId,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var query = db.ProductVariants.AsNoTracking()
            .Where(variant => variant.ProductId == productId && variant.ArchivedAt == null);

        if (!includeInactive)
        {
            query = query.Where(variant => variant.Status == ProductVariantStatus.Active);
        }

        return await query
            .OrderByDescending(variant => variant.IsDefault)
            .ThenBy(variant => variant.Sku)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductMedia>> ListMediaAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken) =>
        await db.ProductMedia.AsNoTracking()
            .Where(media => productIds.Contains(media.ProductId) && media.ArchivedAt == null)
            .OrderByDescending(media => media.IsPrimary)
            .ThenBy(media => media.SortOrder)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Category>> ListCategoriesAsync(CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.NameEn)
            .ToListAsync(cancellationToken);

    public Task<Category?> FindCategoryAsync(string idOrSlug, CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        return db.Categories.AsNoTracking()
            .FirstOrDefaultAsync(category => isId ? category.Id == id : category.Slug == slug, cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> ListCategoriesMatchingAsync(
        string searchText,
        int limit,
        CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .Where(category => category.IsActive
                               && category.ArchivedAt == null
                               && category.SearchText.Contains(searchText))
            .OrderBy(category => category.NameEn)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AttributeLink>> ListCategoryAttributesAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var rows = await db.CategoryAttributes.AsNoTracking()
            .Where(link => link.CategoryId == categoryId)
            .Join(
                db.Attributes.Where(attribute => attribute.IsActive),
                link => link.AttributeId,
                attribute => attribute.Id,
                (link, attribute) => new { link, attribute })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new AttributeLink(row.attribute, row.link))
            .ToArray();
    }

    public async Task<IReadOnlyList<AttributeValue>> ListAttributeValuesAsync(
        IReadOnlyCollection<Guid> attributeIds,
        CancellationToken cancellationToken) =>
        await db.AttributeValues.AsNoTracking()
            .Where(value => attributeIds.Contains(value.AttributeId))
            .OrderBy(value => value.SortOrder)
            .ThenBy(value => value.Code)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AttributeValue>> FindAttributeValuesAsync(
        IReadOnlyCollection<Guid> valueIds,
        CancellationToken cancellationToken) =>
        await db.AttributeValues.AsNoTracking()
            .Where(value => valueIds.Contains(value.Id))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Attribute>> ListAttributesAsync(
        IReadOnlyCollection<string> codes,
        CancellationToken cancellationToken) =>
        await db.Attributes.AsNoTracking()
            .Where(attribute => codes.Contains(attribute.Code))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Attribute>> ListFilterableAttributesAsync(
        Guid? categoryId,
        CancellationToken cancellationToken)
    {
        var query = db.Attributes.AsNoTracking()
            .Where(attribute => attribute.IsFilterable && attribute.IsActive);

        // With a category, only the attributes linked to it are legal `attr.<code>` keys.
        query = categoryId is { } id
            ? query.Where(attribute => db.CategoryAttributes.Any(link => link.CategoryId == id
                                                                          && link.AttributeId == attribute.Id))
            : query.Where(attribute => db.CategoryAttributes.Any(link => link.AttributeId == attribute.Id));

        return await query
            .OrderBy(attribute => attribute.SortOrder)
            .ThenBy(attribute => attribute.Code)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountPublishedProductsByCategoryAsync(
        CancellationToken cancellationToken) =>
        await Published()
            .GroupBy(product => product.CategoryId)
            .Select(group => new { CategoryId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.CategoryId, row => row.Count, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountPublishedProductsByBrandAsync(
        CancellationToken cancellationToken) =>
        await Published()
            .Where(product => product.BrandId != null)
            .GroupBy(product => product.BrandId!.Value)
            .Select(group => new { BrandId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.BrandId, row => row.Count, cancellationToken);

    public async Task<(IReadOnlyList<Brand> Items, int TotalCount)> ListBrandsAsync(
        BrandListFilter filter,
        CancellationToken cancellationToken)
    {
        var query = PublicBrands();

        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = SearchText.Normalize(filter.Query);
            query = query.Where(brand => brand.SearchText.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(filter.Letter))
        {
            var letter = filter.Letter.Trim().ToLowerInvariant();
            query = query.Where(brand => brand.NameEn.ToLower().StartsWith(letter)
                                         || brand.NameAr.ToLower().StartsWith(letter));
        }

        IOrderedQueryable<Brand> ordered = filter.Sort switch
        {
            "newest" => query.OrderByDescending(brand => brand.CreatedAt).ThenBy(brand => brand.Id),
            "productcount" => query
                .OrderByDescending(brand => db.Products.Count(product =>
                    product.BrandId == brand.Id
                    && product.Status == ProductStatus.Published
                    && product.ArchivedAt == null))
                .ThenBy(brand => brand.NameEn)
                .ThenBy(brand => brand.Id),
            _ => query.OrderBy(brand => brand.NameEn).ThenBy(brand => brand.Id),
        };

        var total = await ordered.CountAsync(cancellationToken);
        var items = await ordered
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<Brand?> FindBrandAsync(string idOrSlug, CancellationToken cancellationToken)
    {
        var isId = Guid.TryParse(idOrSlug, out var id);
        var slug = idOrSlug.Trim().ToLowerInvariant();

        return PublicBrands()
            .FirstOrDefaultAsync(brand => isId ? brand.Id == id : brand.Slug == slug, cancellationToken);
    }

    public async Task<IReadOnlyList<Brand>> ListBrandsMatchingAsync(
        string searchText,
        int limit,
        CancellationToken cancellationToken) =>
        await PublicBrands()
            .Where(brand => brand.SearchText.Contains(searchText))
            .OrderBy(brand => brand.NameEn)
            .Take(limit)
            .ToListAsync(cancellationToken);

    /// <summary>`Published` plus a visible category node — an archived branch hides its products (INV-08).</summary>
    private IQueryable<Product> Published() =>
        db.Products.AsNoTracking()
            .Where(product => product.Status == ProductStatus.Published
                              && product.ArchivedAt == null
                              && CatalogFunctions.CategoryVisible(product.CategoryId));

    private IQueryable<Brand> PublicBrands() =>
        db.Brands.AsNoTracking()
            .Where(brand => brand.Status == BrandStatus.Active && brand.ArchivedAt == null);

    private async Task<IQueryable<Product>> FilterAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        var filtered = Published();

        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            var term = query.Text;
            filtered = filtered.Where(product => product.SearchText.Contains(term));
        }

        if (query.CategoryIds.Count > 0)
        {
            var categoryIds = query.CategoryIds.ToArray();
            filtered = filtered.Where(product => categoryIds.Contains(product.CategoryId));
        }

        if (query.BrandIds.Count > 0)
        {
            var brandIds = query.BrandIds.ToArray();
            filtered = filtered.Where(product => product.BrandId != null && brandIds.Contains(product.BrandId.Value));
        }

        if (query.CompanyId is { } companyId)
        {
            filtered = filtered.Where(product => product.SubmittedByCompanyId == companyId);
        }

        if (query.Attributes.Count > 0)
        {
            // One EXISTS-equivalent step: the ids of products whose **single** variant satisfies
            // every predicate. Chaining one EXISTS per predicate would let two variants satisfy
            // two filters, which `02-catalog-filtering.md` §3 forbids.
            var matching = await MatchingProductIdsAsync(query.Attributes, cancellationToken);
            filtered = filtered.Where(product => matching.Contains(product.Id));
        }

        if (query.Cursor is { } cursor && !CatalogFiltering.IsPriceSort(query.Sort))
        {
            filtered = ApplyKeyset(filtered, cursor);
        }

        return filtered;
    }

    /// <summary>
    /// The product ids whose **one** active variant satisfies every predicate (contract §3). The
    /// predicates are combined into a single lambda, so a product cannot match through two
    /// different variants.
    /// </summary>
    private async Task<IReadOnlyCollection<Guid>> MatchingProductIdsAsync(
        IReadOnlyCollection<AttributePredicate> predicates,
        CancellationToken cancellationToken)
    {
        var combined = Combine(predicates.Select(VariantPredicate).ToArray());

        return await db.ProductVariants.AsNoTracking()
            .Where(variant => variant.Status == ProductVariantStatus.Active && variant.ArchivedAt == null)
            .Where(combined)
            .Select(variant => variant.ProductId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>One predicate as a lambda over a single variant row.</summary>
    private static Expression<Func<ProductVariant, bool>> VariantPredicate(AttributePredicate predicate)
    {
        var code = predicate.Code;

        switch (predicate.Operator)
        {
            case AttributeOperator.Equal:
            {
                var json = JsonPair(code, predicate.Values[0]);
                return variant => EF.Functions.JsonContains(variant.Attributes, json);
            }

            case AttributeOperator.In:
            {
                var values = predicate.Values.ToArray();
                return variant => values.Contains(CatalogFunctions.AttributeText(variant.Attributes, code)!);
            }

            case AttributeOperator.NotEqual:
            {
                var json = JsonPair(code, predicate.Values[0]);
                // A variant that omits the attribute does not contain the value, so it passes —
                // the same rule as the in-memory matcher.
                return variant => !EF.Functions.JsonContains(variant.Attributes, json);
            }

            case AttributeOperator.IsTrue:
            case AttributeOperator.IsFalse:
            {
                var json = JsonPair(code, predicate.Operator == AttributeOperator.IsTrue ? "true" : "false");
                return variant => EF.Functions.JsonContains(variant.Attributes, json);
            }

            default:
            {
                var bound = decimal.Parse(predicate.Values[0], NumberStyles.Number, CultureInfo.InvariantCulture);

                return predicate.Operator switch
                {
                    AttributeOperator.GreaterOrEqual => variant =>
                        CatalogFunctions.AttributeNumber(variant.Attributes, code) >= bound,
                    AttributeOperator.LessOrEqual => variant =>
                        CatalogFunctions.AttributeNumber(variant.Attributes, code) <= bound,
                    AttributeOperator.GreaterThan => variant =>
                        CatalogFunctions.AttributeNumber(variant.Attributes, code) > bound,
                    _ => variant => CatalogFunctions.AttributeNumber(variant.Attributes, code) < bound,
                };
            }
        }
    }

    /// <summary>AND-combines lambdas over the same type into one lambda with one parameter.</summary>
    private static Expression<Func<ProductVariant, bool>> Combine(
        IReadOnlyList<Expression<Func<ProductVariant, bool>>> predicates)
    {
        var parameter = Expression.Parameter(typeof(ProductVariant), "variant");
        var body = predicates
            .Select(predicate => new ParameterBinder(predicate.Parameters[0], parameter).Visit(predicate.Body)!)
            .Aggregate(Expression.AndAlso);

        return Expression.Lambda<Func<ProductVariant, bool>>(body, parameter);
    }

    private sealed class ParameterBinder(ParameterExpression source, ParameterExpression target) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == source ? target : base.VisitParameter(node);
    }

    /// <summary>The keyset predicate; its direction must match <see cref="Ordered"/> exactly.</summary>
    private static IQueryable<Product> ApplyKeyset(IQueryable<Product> query, CatalogCursorPosition cursor)
    {
        switch (cursor.Sort)
        {
            case "newest":
            case "relevance":
            {
                var time = DateTimeOffset.Parse(cursor.SortKey, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

                return query.Where(product => product.PublishedAt < time
                                              || (product.PublishedAt == time
                                                  && CatalogFunctions.UuidAfter(cursor.Id, product.Id)));
            }

            case "rating":
            {
                var parts = cursor.SortKey.Split('|');
                var average = decimal.Parse(parts[0], NumberStyles.Number, CultureInfo.InvariantCulture);
                var count = int.Parse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture);

                return query.Where(product => product.RatingAverage < average
                                              || (product.RatingAverage == average && product.RatingCount < count)
                                              || (product.RatingAverage == average
                                                  && product.RatingCount == count
                                                  && CatalogFunctions.UuidAfter(cursor.Id, product.Id)));
            }

            case "name":
                // PostgreSQL compares the column with its collation; the same comparison orders the pages.
                return query.Where(product => string.Compare(product.NameEn, cursor.SortKey) > 0
                                              || (product.NameEn == cursor.SortKey
                                                  && CatalogFunctions.UuidAfter(product.Id, cursor.Id)));

            default:
            {
                // No offer exists before S5, so `price_asc`/`price_desc` fall back to the id order.
                return query.Where(product => CatalogFunctions.UuidAfter(product.Id, cursor.Id));
            }
        }
    }

    private static IQueryable<Product> Ordered(IQueryable<Product> query, string sort) => sort switch
    {
        "newest" or "relevance" => query.OrderByDescending(product => product.PublishedAt)
            .ThenByDescending(product => product.Id),
        "rating" => query.OrderByDescending(product => product.RatingAverage)
            .ThenByDescending(product => product.RatingCount)
            .ThenByDescending(product => product.Id),
        "name" => query.OrderBy(product => product.NameEn).ThenBy(product => product.Id),
        _ => query.OrderBy(product => product.Id),
    };

    private async Task<IReadOnlyList<CatalogProductRow>> HydrateAsync(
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

        var brands = await db.Brands.AsNoTracking()
            .Where(brand => brandIds.Contains(brand.Id))
            .ToDictionaryAsync(brand => brand.Id, cancellationToken);

        var categories = await db.Categories.AsNoTracking()
            .Where(category => categoryIds.Contains(category.Id))
            .ToDictionaryAsync(category => category.Id, cancellationToken);

        var primaryImages = await db.ProductMedia.AsNoTracking()
            .Where(media => ids.Contains(media.ProductId) && media.IsPrimary && media.ArchivedAt == null)
            .ToDictionaryAsync(media => media.ProductId, cancellationToken);

        var offers = await ListOfferSummariesAsync(ids, cancellationToken);

        return products.Select(product => new CatalogProductRow(
                product,
                product.BrandId is { } brandId && brands.TryGetValue(brandId, out var brand) ? brand : null,
                categories[product.CategoryId],
                primaryImages.TryGetValue(product.Id, out var image) ? image : null,
                offers.TryGetValue(product.Id, out var summary) ? summary : null))
            .ToArray();
    }

    public async Task<IReadOnlyDictionary<Guid, OfferSummary>> ListOfferSummariesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, OfferSummary>();
        }

        var offers = await EligibleOffers()
            .Where(offer => productIds.Contains(offer.ProductId))
            .Select(offer => new { offer.Id, offer.ProductId, offer.CompanyId, offer.Price })
            .ToListAsync(cancellationToken);

        if (offers.Count == 0)
        {
            return new Dictionary<Guid, OfferSummary>();
        }

        var offerIds = offers.Select(offer => offer.Id).ToArray();
        var stock = await db.Inventories.AsNoTracking()
            .Where(inventory => offerIds.Contains(inventory.SellerOfferId))
            .Select(inventory => new { inventory.SellerOfferId, inventory.QuantityOnHand, inventory.QuantityReserved })
            .ToDictionaryAsync(row => row.SellerOfferId, cancellationToken);

        return offers
            .GroupBy(offer => offer.ProductId)
            .ToDictionary(
                group => group.Key,
                group => new OfferSummary(
                    group.Min(offer => offer.Price),
                    group.Max(offer => offer.Price),
                    group.Select(offer => offer.CompanyId).Distinct().Count(),
                    group.Any(offer => stock.TryGetValue(offer.Id, out var row)
                                       && row.QuantityOnHand - row.QuantityReserved > 0)));
    }

    public async Task<IReadOnlyDictionary<Guid, VariantOfferSummary>> ListVariantOfferSummariesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, VariantOfferSummary>();
        }

        var offers = await EligibleOffers()
            .Where(offer => productIds.Contains(offer.ProductId))
            .Select(offer => new { offer.Id, offer.ProductVariantId, offer.Price })
            .ToListAsync(cancellationToken);

        if (offers.Count == 0)
        {
            return new Dictionary<Guid, VariantOfferSummary>();
        }

        var offerIds = offers.Select(offer => offer.Id).ToArray();
        var stock = await db.Inventories.AsNoTracking()
            .Where(inventory => offerIds.Contains(inventory.SellerOfferId))
            .Select(inventory => new
            {
                inventory.SellerOfferId,
                Free = inventory.QuantityOnHand - inventory.QuantityReserved,
            })
            .ToDictionaryAsync(row => row.SellerOfferId, cancellationToken);

        return offers
            .GroupBy(offer => offer.ProductVariantId)
            .ToDictionary(
                group => group.Key,
                group => new VariantOfferSummary(
                    group.Min(offer => offer.Price),
                    group.Sum(offer => stock.TryGetValue(offer.Id, out var row) ? Math.Max(0, row.Free) : 0)));
    }

    /// <summary>The canonical single-pair `jsonb` document used by the containment operators.</summary>
    private static string JsonPair(string code, string value) =>
        JsonSerializer.Serialize(new Dictionary<string, string>(StringComparer.Ordinal) { [code] = value });
}

