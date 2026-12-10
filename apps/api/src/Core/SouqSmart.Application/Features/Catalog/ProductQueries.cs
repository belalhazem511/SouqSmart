using Attribute = SouqSmart.Domain.Entities.Attribute;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>`GET /products/:id` — id **or** slug. A non-published product is `404` (INV-08).</summary>
public sealed record GetProductQuery(string IdOrSlug) : IAnonymousRequest, IRequest<ProductDetailDto>;

public sealed class GetProductValidator : AbstractValidator<GetProductQuery>
{
    public GetProductValidator() => RuleFor(x => x.IdOrSlug).NotEmpty().MaximumLength(200);
}

public sealed class GetProductHandler(ICatalogStore store)
    : IRequestHandler<GetProductQuery, ProductDetailDto>
{
    public async Task<ProductDetailDto> Handle(GetProductQuery request, CancellationToken cancellationToken)
    {
        var row = await store.FindPublishedProductAsync(request.IdOrSlug, cancellationToken)
            ?? throw new NotFoundException();

        var media = await store.ListMediaAsync([row.Product.Id], cancellationToken);
        var variants = await store.ListVariantsAsync(row.Product.Id, includeInactive: false, cancellationToken);
        var links = await store.ListCategoryAttributesAsync(row.Category.Id, cancellationToken);

        var attributeIds = links.Select(link => link.Attribute.Id).Distinct().ToArray();
        var values = await store.ListAttributeValuesAsync(attributeIds, cancellationToken);
        var definitions = links.ToDictionary(link => link.Attribute.Code, link => link.Attribute, StringComparer.Ordinal);
        var labels = BuildLabels(links.Select(link => link.Attribute).ToArray(), values);

        var attributes = links
            .OrderBy(link => link.Link.SortOrder)
            .ThenBy(link => link.Attribute.SortOrder)
            .Select(link => new ProductAttributeDto(
                link.Attribute.Id,
                link.Attribute.Code,
                link.Attribute.NameAr,
                link.Attribute.NameEn,
                Group: null,
                values
                    .Where(value => value.AttributeId == link.Attribute.Id && value.IsActive)
                    .OrderBy(value => value.SortOrder)
                    .Select(value => new ProductAttributeValueDto(value.Id, value.Code, value.ValueAr, value.ValueEn))
                    .ToArray()))
            .ToArray();

        var mediaDtos = media.Select(item => item.ToDto()).ToArray();
        var variantOffers = await store.ListVariantOfferSummariesAsync([row.Product.Id], cancellationToken);
        var variantDtos = variants
            .Select(variant => variant.ToDto(
                definitions,
                labels,
                [],
                variantOffers.TryGetValue(variant.Id, out var summary) ? summary : null))
            .ToArray();

        return new ProductDetailDto(
            row.ToCard(),
            row.Product.DescriptionAr,
            row.Product.DescriptionEn,
            row.Product.ShortDescriptionAr,
            row.Product.ShortDescriptionEn,
            attributes,
            variantDtos,
            mediaDtos,
            Specifications(links, variants.FirstOrDefault(variant => variant.IsDefault) ?? variants.FirstOrDefault(), labels),
            new RatingDto(row.Product.RatingAverage, row.Product.RatingCount));
    }

    internal static Dictionary<string, (string Ar, string En)> BuildLabels(
        IReadOnlyList<Attribute> attributes,
        IReadOnlyList<AttributeValue> values)
    {
        var codeById = attributes.ToDictionary(attribute => attribute.Id, attribute => attribute.Code);

        return values
            .Where(value => codeById.ContainsKey(value.AttributeId))
            .GroupBy(value => $"{codeById[value.AttributeId]}\u001f{value.Code}")
            .ToDictionary(
                group => group.Key,
                group => (group.First().ValueAr, group.First().ValueEn),
                StringComparer.Ordinal);
    }

    private static SpecificationDto[] Specifications(
        IReadOnlyList<AttributeLink> links,
        ProductVariant? variant,
        IReadOnlyDictionary<string, (string Ar, string En)> labels)
    {
        if (variant is null)
        {
            return [];
        }

        return links
            .Select(link => (link, valueCode: VariantAttributes.ValueOf(variant.Attributes, link.Attribute.Code)))
            .Where(pair => pair.valueCode is not null)
            .Select(pair =>
            {
                labels.TryGetValue($"{pair.link.Attribute.Code}\u001f{pair.valueCode}", out var label);

                return new SpecificationDto(
                    pair.link.Attribute.Code,
                    pair.link.Attribute.NameAr,
                    pair.link.Attribute.NameEn,
                    pair.link.Attribute.Unit,
                    pair.valueCode,
                    label.Ar,
                    label.En);
            })
            .ToArray();
    }
}

/// <summary>`GET /products/:id/variants` — the OD-44 attributes as a stable array shape.</summary>
public sealed record ListProductVariantsQuery(
    string ProductId,
    bool? InStock,
    string[] AttributeValueIds) : IAnonymousRequest, IRequest<VariantDto[]>;

public sealed class ListProductVariantsValidator : AbstractValidator<ListProductVariantsQuery>
{
    public ListProductVariantsValidator() => RuleFor(x => x.ProductId).NotEmpty().MaximumLength(200);
}

public sealed class ListProductVariantsHandler(ICatalogStore store)
    : IRequestHandler<ListProductVariantsQuery, VariantDto[]>
{
    public async Task<VariantDto[]> Handle(ListProductVariantsQuery request, CancellationToken cancellationToken)
    {
        var row = await store.FindPublishedProductAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException();

        var variants = await store.ListVariantsAsync(row.Product.Id, includeInactive: false, cancellationToken);

        if (request.AttributeValueIds.Length > 0)
        {
            var ids = new List<Guid>();

            foreach (var value in request.AttributeValueIds)
            {
                if (!Guid.TryParse(value, out var valueId))
                {
                    throw new BusinessRuleException(ErrorCodes.InvalidFilter);
                }

                ids.Add(valueId);
            }

            var values = await store.FindAttributeValuesAsync(ids, cancellationToken);

            if (values.Count != ids.Distinct().Count())
            {
                throw new BusinessRuleException(ErrorCodes.InvalidFilter);
            }

            var codes = values.Select(value => value.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

            variants = variants
                .Where(variant => VariantAttributes.Parse(variant.Attributes).Values.Any(codes.Contains))
                .ToArray();
        }

        var links = await store.ListCategoryAttributesAsync(row.Category.Id, cancellationToken);
        var attributeIds = links.Select(link => link.Attribute.Id).Distinct().ToArray();
        var attributeValues = await store.ListAttributeValuesAsync(attributeIds, cancellationToken);
        var definitions = links.ToDictionary(link => link.Attribute.Code, link => link.Attribute, StringComparer.Ordinal);
        var labels = GetProductHandler.BuildLabels(links.Select(link => link.Attribute).ToArray(), attributeValues);
        var offers = await store.ListVariantOfferSummariesAsync([row.Product.Id], cancellationToken);

        return variants
            .Select(variant => (variant, offer: offers.TryGetValue(variant.Id, out var summary) ? summary : null))
            .Where(pair => request.InStock != true || pair.offer?.AvailableQuantity > 0)
            .Select(pair => pair.variant.ToDto(definitions, labels, [], pair.offer))
            .ToArray();
    }
}

/// <summary>
/// `POST /products/compare` — 2 to 4 published products. The route is read-only; `POST` carries
/// the id list because it does not fit a clean query string (contract note).
/// </summary>
public sealed record CompareProductsQuery(Guid[] ProductIds) : IAnonymousRequest, IRequest<CompareResultDto>;

public sealed class CompareProductsValidator : AbstractValidator<CompareProductsQuery>
{
    public CompareProductsValidator()
    {
        RuleFor(x => x.ProductIds).NotNull().Must(ids => ids.Length is >= 2 and <= 4)
            .WithMessage("compare needs 2 to 4 products.");
        RuleFor(x => x.ProductIds).Must(ids => ids.Distinct().Count() == ids.Length)
            .WithMessage("product ids must be distinct.");
    }
}

public sealed class CompareProductsHandler(ICatalogStore store)
    : IRequestHandler<CompareProductsQuery, CompareResultDto>
{
    public async Task<CompareResultDto> Handle(CompareProductsQuery request, CancellationToken cancellationToken)
    {
        var rows = new List<CatalogProductRow>();

        foreach (var productId in request.ProductIds)
        {
            // Any unknown or unpublished id makes the whole comparison `404`, never a partial table.
            rows.Add(await store.FindPublishedProductAsync(productId.ToString(), cancellationToken)
                ?? throw new NotFoundException());
        }

        var variants = new Dictionary<Guid, ProductVariant?>();

        foreach (var row in rows)
        {
            var productVariants = await store.ListVariantsAsync(row.Product.Id, includeInactive: false, cancellationToken);
            variants[row.Product.Id] = productVariants.FirstOrDefault(variant => variant.IsDefault)
                ?? productVariants.FirstOrDefault();
        }

        var codes = variants.Values
            .Where(variant => variant is not null)
            .SelectMany(variant => VariantAttributes.Parse(variant!.Attributes).Keys)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var attributes = await store.ListAttributesAsync(codes, cancellationToken);
        var attributeById = attributes.ToDictionary(attribute => attribute.Id);
        var values = await store.ListAttributeValuesAsync(attributeById.Keys.ToArray(), cancellationToken);
        var labels = GetProductHandler.BuildLabels(attributes, values);

        var compared = attributes
            .OrderBy(attribute => attribute.SortOrder)
            .ThenBy(attribute => attribute.Code, StringComparer.Ordinal)
            .Select(attribute =>
            {
                var perProduct = rows.Select(row =>
                {
                    var valueCode = variants[row.Product.Id] is { } variant
                        ? VariantAttributes.ValueOf(variant.Attributes, attribute.Code)
                        : null;

                    labels.TryGetValue($"{attribute.Code}\u001f{valueCode}", out var label);

                    return new CompareValueDto(row.Product.Id, label.Ar, label.En, valueCode);
                }).ToArray();

                var allEqual = perProduct[0].ValueCode is not null
                    && perProduct.All(value => string.Equals(value.ValueCode, perProduct[0].ValueCode, StringComparison.Ordinal));

                return new CompareAttributeDto(
                    attribute.Code,
                    attribute.NameAr,
                    attribute.NameEn,
                    attribute.Unit,
                    perProduct,
                    allEqual);
            })
            .ToArray();

        return new CompareResultDto(
            rows.Select(row => row.ToCard()).ToArray(),
            compared,
            compared.Where(attribute => !attribute.AllEqual).Select(attribute => attribute.Code).ToArray());
    }
}

