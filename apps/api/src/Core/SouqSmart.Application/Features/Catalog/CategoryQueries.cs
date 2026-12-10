using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>
/// `GET /categories` — the tree, cut at `depth` (1–4). Not paginated: a category tree is bounded,
/// and `depth` is the limiter.
/// </summary>
public sealed record ListCategoriesQuery(
    Guid? ParentId,
    int Depth,
    bool IncludeCounts) : IAnonymousRequest, IRequest<CategoryTreeDto[]>;

public sealed class ListCategoriesValidator : AbstractValidator<ListCategoriesQuery>
{
    public ListCategoriesValidator() => RuleFor(x => x.Depth).InclusiveBetween(1, Category.MaximumDepth);
}

public sealed class ListCategoriesHandler(ICatalogStore store)
    : IRequestHandler<ListCategoriesQuery, CategoryTreeDto[]>
{
    public async Task<CategoryTreeDto[]> Handle(ListCategoriesQuery request, CancellationToken cancellationToken)
    {
        var visible = CatalogCategories.Visible(await store.ListCategoriesAsync(cancellationToken));

        var counts = request.IncludeCounts
            ? await store.CountPublishedProductsByCategoryAsync(cancellationToken)
            : new Dictionary<Guid, int>();

        return CatalogCategories.Tree(visible, request.ParentId, request.Depth, counts);
    }
}

/// <summary>
/// `GET /categories/:id/attributes` — exactly the codes `attr.&lt;code&gt;` accepts and the values a
/// filter may use. It is the contract's source of truth for facets (filtering doc §2).
/// </summary>
public sealed record GetCategoryAttributesQuery(
    string CategoryId,
    bool IncludeValues) : IAnonymousRequest, IRequest<CategoryAttributeDto[]>;

public sealed class GetCategoryAttributesValidator : AbstractValidator<GetCategoryAttributesQuery>
{
    public GetCategoryAttributesValidator() => RuleFor(x => x.CategoryId).NotEmpty().MaximumLength(160);
}

public sealed class GetCategoryAttributesHandler(ICatalogStore store)
    : IRequestHandler<GetCategoryAttributesQuery, CategoryAttributeDto[]>
{
    public async Task<CategoryAttributeDto[]> Handle(
        GetCategoryAttributesQuery request,
        CancellationToken cancellationToken)
    {
        var category = await store.FindCategoryAsync(request.CategoryId, cancellationToken)
            ?? throw new NotFoundException();

        // An archived branch is not publicly readable, even by direct id (INV-08).
        var all = await store.ListCategoriesAsync(cancellationToken);
        var visible = CatalogCategories.Visible(all);

        if (!visible.ContainsKey(category.Id))
        {
            throw new NotFoundException();
        }

        var links = await store.ListCategoryAttributesAsync(category.Id, cancellationToken);

        var values = request.IncludeValues
            ? await store.ListAttributeValuesAsync(
                links.Select(link => link.Attribute.Id).Distinct().ToArray(),
                cancellationToken)
            : [];

        return links
            .OrderBy(link => link.Link.SortOrder)
            .ThenBy(link => link.Attribute.SortOrder)
            .Select(link => new CategoryAttributeDto(
                link.Attribute.Id,
                link.Attribute.Code,
                link.Attribute.NameAr,
                link.Attribute.NameEn,
                link.Attribute.DataType.ToString(),
                link.Attribute.Unit,
                link.Attribute.IsFilterable,
                link.Link.IsRequired || link.Attribute.IsRequired,
                link.Attribute.IsVariantAxis,
                // The approved schema has no attribute group column, so the field stays null.
                Group: null,
                request.IncludeValues
                    ? values
                        .Where(value => value.AttributeId == link.Attribute.Id && value.IsActive)
                        .OrderBy(value => value.SortOrder)
                        .Select(value => new CategoryAttributeValueDto(value.Id, value.Code, value.ValueAr, value.ValueEn))
                        .ToArray()
                    : null))
            .ToArray();
    }
}
