using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>`GET /brands` — offset paged (OD-20), default 50, sorted by name.</summary>
public sealed record ListBrandsQuery(
    string? Q,
    string? Letter,
    string Sort,
    int PageIndex,
    int PageSize) : IAnonymousRequest, IRequest<PaginatedResponse<BrandDto>>;

public sealed class ListBrandsValidator : AbstractValidator<ListBrandsQuery>
{
    private static readonly string[] Sorts = ["name", "productcount", "newest"];

    public ListBrandsValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Q).MaximumLength(120);
        RuleFor(x => x.Letter).MaximumLength(4);
        RuleFor(x => x.Sort).Must(value => Sorts.Contains(value.Trim().ToLowerInvariant(), StringComparer.Ordinal))
            .WithMessage("sort must be name, productCount or newest.");
    }
}

public sealed class ListBrandsHandler(ICatalogStore store)
    : IRequestHandler<ListBrandsQuery, PaginatedResponse<BrandDto>>
{
    public async Task<PaginatedResponse<BrandDto>> Handle(ListBrandsQuery request, CancellationToken cancellationToken)
    {
        var filter = new BrandListFilter(
            request.Q,
            request.Letter,
            request.Sort.Trim().ToLowerInvariant(),
            request.PageIndex,
            request.PageSize);

        var (items, total) = await store.ListBrandsAsync(filter, cancellationToken);
        var counts = await store.CountPublishedProductsByBrandAsync(cancellationToken);

        return new PaginatedResponse<BrandDto>(
            request.PageIndex,
            request.PageSize,
            total,
            items.Select(brand => brand.ToDto(counts)).ToArray());
    }
}
