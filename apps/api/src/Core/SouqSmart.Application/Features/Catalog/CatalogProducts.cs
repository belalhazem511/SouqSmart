using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>
/// The query surface shared by `GET /products`, `GET /brands/:id/products` and
/// `GET /companies/:id/products`. They build the same <see cref="CatalogQuery"/>, so a
/// difference between them can only come from the extra filter, never from the pipeline.
/// </summary>
public sealed record ProductSearchInput(
    string? Text,
    Guid? CategoryId,
    string[] BrandIds,
    Guid? CompanyId,
    string? Sort,
    string? Cursor,
    int Limit,
    IReadOnlyDictionary<string, string[]> Parameters);

public static class CatalogProductSearch
{
    public static async Task<CursorPage<ProductCardDto>> RunAsync(
        ICatalogStore store,
        ProductSearchInput input,
        CancellationToken cancellationToken)
    {
        var sort = CatalogFiltering.NormalizeSort(input.Sort, !string.IsNullOrWhiteSpace(input.Text));

        var brandIds = new List<Guid>();

        foreach (var value in input.BrandIds)
        {
            if (!Guid.TryParse(value, out var brandId))
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }

            brandIds.Add(brandId);
        }

        var categories = CatalogCategories.Visible(await store.ListCategoriesAsync(cancellationToken));

        var categoryIds = Array.Empty<Guid>();
        var hasCategoryFilter = input.CategoryId is not null;

        if (input.CategoryId is { } categoryId)
        {
            categoryIds = CatalogCategories.WithDescendants(categories, categoryId).ToArray();

            if (categoryIds.Length == 0)
            {
                // An unknown or archived category matches nothing; it is not a 404 on a list route.
                return new CursorPage<ProductCardDto>([], null, input.Limit);
            }
        }

        var filterable = await store.ListFilterableAttributesAsync(input.CategoryId, cancellationToken);
        var predicates = CatalogFiltering.ParseAttributes(input.Parameters, filterable);

        var filterHash = CatalogFiltering.FilterHash(Canonical(
            input.Text, input.CategoryId, brandIds, input.CompanyId, predicates, sort));

        var position = input.Cursor is null
            ? null
            : CatalogFiltering.DecodeCursor(input.Cursor, sort, filterHash);

        var query = new CatalogQuery(
            CatalogTextQuery(input.Text),
            hasCategoryFilter ? categoryIds : [],
            brandIds,
            input.CompanyId,
            predicates,
            sort,
            position,
            input.Limit);

        var (rows, hasMore) = await store.ListProductsAsync(query, cancellationToken);

        var cards = rows.Select(row => row.ToCard()).ToArray();

        var nextCursor = hasMore && rows.Count > 0
            ? CatalogFiltering.EncodeCursor(
                sort,
                CatalogMapping.SortKeyOf(rows[^1].Product, sort),
                rows[^1].Product.Id,
                filterHash)
            : null;

        return new CursorPage<ProductCardDto>(cards, nextCursor, input.Limit);
    }

    /// <summary>A 2-character minimum after normalization (contract: shorter is `400`).</summary>
    public static string? NormalizeText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var normalized = Domain.Catalog.SearchText.Normalize(text);

        if (normalized.Length < Domain.Catalog.SearchText.MinimumQueryLength)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return normalized;
    }

    private static string? CatalogTextQuery(string? text) => NormalizeText(text);

    private static string Canonical(
        string? text,
        Guid? categoryId,
        IReadOnlyCollection<Guid> brandIds,
        Guid? companyId,
        IReadOnlyCollection<AttributePredicate> predicates,
        string sort)
    {
        var attributes = string.Join(
            ";",
            predicates
                .Select(predicate => $"{predicate.Code}:{predicate.Operator}:{string.Join(",", predicate.Values)}")
                .OrderBy(value => value, StringComparer.Ordinal));

        return $"{CatalogTextQuery(text)}|{categoryId}|{string.Join(",", brandIds.OrderBy(id => id))}|{companyId}|{attributes}|{sort}";
    }
}

/// <summary>`GET /products` — public browse, cursor paged (OD-20).</summary>
public sealed record ListProductsQuery(
    string? Q,
    Guid? CategoryId,
    string[] BrandIds,
    Guid? CompanyId,
    string? Sort,
    string? Cursor,
    int Limit,
    IReadOnlyDictionary<string, string[]> Parameters) : IAnonymousRequest, IRequest<CursorPage<ProductCardDto>>;

public sealed class ListProductsValidator : AbstractValidator<ListProductsQuery>
{
    public ListProductsValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, CatalogFiltering.MaximumLimit);
        RuleFor(x => x.Q).MaximumLength(120);
    }
}

public sealed class ListProductsHandler(ICatalogStore store)
    : IRequestHandler<ListProductsQuery, CursorPage<ProductCardDto>>
{
    public Task<CursorPage<ProductCardDto>> Handle(ListProductsQuery request, CancellationToken cancellationToken) =>
        CatalogProductSearch.RunAsync(
            store,
            new ProductSearchInput(
                request.Q,
                request.CategoryId,
                request.BrandIds,
                request.CompanyId,
                request.Sort,
                request.Cursor,
                request.Limit,
                request.Parameters),
            cancellationToken);
}

/// <summary>`GET /brands/:id/products` — the same query with the brand fixed.</summary>
public sealed record ListBrandProductsQuery(
    string BrandId,
    string? Q,
    Guid? CategoryId,
    string? Sort,
    string? Cursor,
    int Limit,
    IReadOnlyDictionary<string, string[]> Parameters) : IAnonymousRequest, IRequest<CursorPage<ProductCardDto>>;

public sealed class ListBrandProductsValidator : AbstractValidator<ListBrandProductsQuery>
{
    public ListBrandProductsValidator()
    {
        RuleFor(x => x.BrandId).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Limit).InclusiveBetween(1, CatalogFiltering.MaximumLimit);
        RuleFor(x => x.Q).MaximumLength(120);
    }
}

public sealed class ListBrandProductsHandler(ICatalogStore store)
    : IRequestHandler<ListBrandProductsQuery, CursorPage<ProductCardDto>>
{
    public async Task<CursorPage<ProductCardDto>> Handle(
        ListBrandProductsQuery request,
        CancellationToken cancellationToken)
    {
        var brand = await store.FindBrandAsync(request.BrandId, cancellationToken)
            ?? throw new NotFoundException();

        return await CatalogProductSearch.RunAsync(
            store,
            new ProductSearchInput(
                request.Q,
                request.CategoryId,
                [brand.Id.ToString()],
                CompanyId: null,
                request.Sort,
                request.Cursor,
                request.Limit,
                request.Parameters),
            cancellationToken);
    }
}

/// <summary>
/// `GET /companies/:id/products` — the first cross-slice read of S3. The company must be
/// publicly visible (S2's rule), and only **published** products it submitted are listed.
/// </summary>
public sealed record ListCompanyProductsQuery(
    string CompanyId,
    string? Q,
    Guid? CategoryId,
    string? Sort,
    string? Cursor,
    int Limit,
    IReadOnlyDictionary<string, string[]> Parameters) : IAnonymousRequest, IRequest<CursorPage<ProductCardDto>>;

public sealed class ListCompanyProductsValidator : AbstractValidator<ListCompanyProductsQuery>
{
    public ListCompanyProductsValidator()
    {
        RuleFor(x => x.CompanyId).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Limit).InclusiveBetween(1, CatalogFiltering.MaximumLimit);
        RuleFor(x => x.Q).MaximumLength(120);
    }
}

public sealed class ListCompanyProductsHandler(ICatalogStore catalog, ICompanyStore companies)
    : IRequestHandler<ListCompanyProductsQuery, CursorPage<ProductCardDto>>
{
    public async Task<CursorPage<ProductCardDto>> Handle(
        ListCompanyProductsQuery request,
        CancellationToken cancellationToken)
    {
        // Re-uses S2's public-company rule: a draft, suspended or archived company is `404`.
        var company = await companies.FindPublicAsync(request.CompanyId, cancellationToken)
            ?? throw new NotFoundException();

        return await CatalogProductSearch.RunAsync(
            catalog,
            new ProductSearchInput(
                request.Q,
                request.CategoryId,
                [],
                company.Id,
                request.Sort,
                request.Cursor,
                request.Limit,
                request.Parameters),
            cancellationToken);
    }
}
