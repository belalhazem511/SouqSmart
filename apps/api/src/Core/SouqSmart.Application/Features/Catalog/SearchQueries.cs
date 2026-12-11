using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>
/// `GET /search` — products, brands and categories for one normalized query. `totalApprox` is
/// the product count for the same filters; it is never a pagination total (contract note).
/// </summary>
public sealed record SearchQuery(
    string? Q,
    string Type,
    Guid? CategoryId,
    string? Sort,
    string? Cursor,
    int Limit,
    IReadOnlyDictionary<string, string[]> Parameters) : IAnonymousRequest, IRequest<SearchResultDto>;

public sealed class SearchValidator : AbstractValidator<SearchQuery>
{
    private static readonly string[] Types = ["product", "brand", "category", "all"];

    public SearchValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, CatalogFiltering.MaximumLimit);
        RuleFor(x => x.Type).Must(value => Types.Contains(value.Trim().ToLowerInvariant(), StringComparer.Ordinal))
            .WithMessage("type must be product, brand, category or all.");
    }
}

public sealed class SearchHandler(ICatalogStore store)
    : IRequestHandler<SearchQuery, SearchResultDto>
{
    private const int SectionLimit = 10;

    public async Task<SearchResultDto> Handle(SearchQuery request, CancellationToken cancellationToken)
    {
        var term = SearchText.Normalize(request.Q);

        // Shorter than two characters after normalization is a validation error, not an empty page.
        if (term.Length < SearchText.MinimumQueryLength)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var type = request.Type.Trim().ToLowerInvariant();
        var includesProducts = type is "product" or "all";

        var products = includesProducts
            ? await CatalogProductSearch.RunAsync(
                store,
                new ProductSearchInput(
                    term,
                    request.CategoryId,
                    [],
                    CompanyId: null,
                    request.Sort,
                    request.Cursor,
                    request.Limit,
                    request.Parameters),
                cancellationToken)
            : new CursorPage<ProductCardDto>([], null, request.Limit);

        var brands = type is "brand" or "all"
            ? await store.ListBrandsMatchingAsync(term, SectionLimit, cancellationToken)
            : [];

        var categories = type is "category" or "all"
            ? await store.ListCategoriesMatchingAsync(term, SectionLimit, cancellationToken)
            : [];

        var brandCounts = brands.Count == 0
            ? new Dictionary<Guid, int>()
            : await store.CountPublishedProductsByBrandAsync(cancellationToken);

        var visibleCategories = CatalogCategories.Visible(await store.ListCategoriesAsync(cancellationToken));

        var totalApprox = 0;

        if (includesProducts)
        {
            totalApprox = await store.CountProductsAsync(
                await BuildQueryAsync(store, term, request, cancellationToken),
                cancellationToken);
        }

        var suggestions = products.Data
            .Select(card => card.NameEn)
            .Concat(brands.Select(brand => brand.NameEn))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();

        return new SearchResultDto(
            products,
            brands.Select(brand => brand.ToDto(brandCounts)).ToArray(),
            categories
                .Where(category => visibleCategories.ContainsKey(category.Id))
                .Select(category => new CategoryTreeDto(
                    category.Id,
                    category.Slug,
                    category.NameAr,
                    category.NameEn,
                    category.ParentId,
                    IconUrl: null,
                    ProductCount: 0,
                    Children: []))
                .ToArray(),
            suggestions,
            totalApprox);
    }

    /// <summary>Same query the product section runs, without a cursor — used only for the count.</summary>
    private static async Task<CatalogQuery> BuildQueryAsync(
        ICatalogStore store,
        string term,
        SearchQuery request,
        CancellationToken cancellationToken)
    {
        var filterable = await store.ListFilterableAttributesAsync(request.CategoryId, cancellationToken);
        var predicates = CatalogFiltering.ParseAttributes(request.Parameters, filterable);
        var sort = CatalogFiltering.NormalizeSort(request.Sort, hasText: true);

        var categories = CatalogCategories.Visible(await store.ListCategoriesAsync(cancellationToken));
        var categoryIds = request.CategoryId is { } categoryId
            ? CatalogCategories.WithDescendants(categories, categoryId)
            : [];

        return new CatalogQuery(term, categoryIds, [], null, predicates, sort, Cursor: null, request.Limit);
    }
}
