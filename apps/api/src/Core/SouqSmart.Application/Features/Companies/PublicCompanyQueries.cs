using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Companies;

/// <summary>
/// `GET /companies`. Only an approved company is public; a suspended or archived one is
/// absent from the list, not marked (INV-08 semantics applied to companies).
/// </summary>
public sealed record ListPublicCompaniesQuery(
    string? Query,
    Guid? CompanyTypeId,
    bool VerifiedOnly,
    string Sort,
    int PageIndex,
    int PageSize) : IAnonymousRequest, IRequest<PaginatedResponse<CompanySummaryDto>>;

public sealed class ListPublicCompaniesValidator : AbstractValidator<ListPublicCompaniesQuery>
{
    private static readonly string[] Sorts = ["rating", "name", "newest", "productCount"];

    public ListPublicCompaniesValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
        RuleFor(x => x.Sort).Must(value => Sorts.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("sort must be rating, name, newest or productCount.");
    }
}

public sealed class ListPublicCompaniesHandler(ICompanyStore store)
    : IRequestHandler<ListPublicCompaniesQuery, PaginatedResponse<CompanySummaryDto>>
{
    public async Task<PaginatedResponse<CompanySummaryDto>> Handle(
        ListPublicCompaniesQuery request,
        CancellationToken cancellationToken)
    {
        var (items, total) = await store.ListPublicAsync(
            new CompanyListFilter(
                request.Query,
                request.CompanyTypeId,
                request.VerifiedOnly,
                request.Sort.ToLowerInvariant(),
                request.PageIndex,
                request.PageSize),
            cancellationToken);

        var badges = await store.ListBadgesAsync(items.Select(company => company.Id).ToArray(), cancellationToken);

        var rows = items
            .Select(company => company.ToSummary(
                badges.Where(badge => badge.CompanyId == company.Id).Select(badge => badge.BadgeType.ToString()).ToArray(),
                null))
            .ToArray();

        return new PaginatedResponse<CompanySummaryDto>(request.PageIndex, request.PageSize, total, rows);
    }
}

/// <summary>`GET /companies/:id` — id or slug. A non-public company is `404`, never `403`.</summary>
public sealed record GetPublicCompanyQuery(string IdOrSlug) : IAnonymousRequest, IRequest<CompanyDetailDto>;

public sealed class GetPublicCompanyValidator : AbstractValidator<GetPublicCompanyQuery>
{
    public GetPublicCompanyValidator() => RuleFor(x => x.IdOrSlug).NotEmpty().MaximumLength(160);
}

public sealed class GetPublicCompanyHandler(ICompanyStore store)
    : IRequestHandler<GetPublicCompanyQuery, CompanyDetailDto>
{
    public async Task<CompanyDetailDto> Handle(GetPublicCompanyQuery request, CancellationToken cancellationToken)
    {
        var company = await store.FindPublicAsync(request.IdOrSlug, cancellationToken)
            ?? throw new NotFoundException();

        var badges = await store.ListBadgesAsync([company.Id], cancellationToken);
        var areas = await store.ListServiceAreasAsync(company.Id, cancellationToken);

        return company.ToDetail(
            badges.Select(badge => badge.BadgeType.ToString()).ToArray(),
            areas.Where(area => area.IsActive).Select(area => $"{area.Governorate}/{area.City}").ToArray());
    }
}
