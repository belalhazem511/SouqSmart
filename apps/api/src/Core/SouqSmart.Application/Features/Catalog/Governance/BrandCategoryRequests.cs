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

namespace SouqSmart.Application.Features.Catalog.Governance;

/// <summary>A create that is idempotent per pending request: `Created` picks `201` or `200`.</summary>
public sealed record BrandRequestResult(BrandRequestDto Dto, bool Created);

public sealed record CategoryRequestResult(CategoryRequestDto Dto, bool Created);

/// <summary>`POST /vendor/brand-requests`. The company comes from the membership, never the body.</summary>
public sealed record CreateBrandRequestCommand(
    string NameAr,
    string NameEn,
    Guid? LogoFileAssetId,
    string? Website,
    string? Note) : IRequirePermission, IRequest<BrandRequestResult>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class CreateBrandRequestValidator : AbstractValidator<CreateBrandRequestCommand>
{
    public CreateBrandRequestValidator()
    {
        RuleFor(x => x.NameAr).NotEmpty().MaximumLength(150);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Website).MaximumLength(300);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class CreateBrandRequestHandler(
    ICatalogGovernanceStore store,
    ICompanyStore companies,
    IFileAssetStore files,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<CreateBrandRequestCommand, BrandRequestResult>
{
    public async Task<BrandRequestResult> Handle(
        CreateBrandRequestCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, forWriting: true);
        var now = clock.UtcNow;

        if (request.LogoFileAssetId is { } logoId
            && await files.FindOwnedAsync(logoId, caller.UserId, cancellationToken) is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (await store.FindBrandByNameAsync(request.NameAr, cancellationToken) is not null
            || await store.FindBrandByNameAsync(request.NameEn, cancellationToken) is not null)
        {
            throw new BusinessRuleException(ErrorCodes.DuplicateBrand);
        }

        if (await store.FindOpenBrandRequestAsync(company.Id, request.NameEn, cancellationToken) is { } pending)
        {
            return new BrandRequestResult(ToDto(pending, company.DisplayNameEn), Created: false);
        }

        var brandRequest = BrandRequest.Submit(
            company.Id,
            request.NameAr,
            request.NameEn,
            request.LogoFileAssetId,
            request.Website,
            request.Note,
            now);

        await store.AddBrandRequestAsync(brandRequest, cancellationToken);
        store.AddAudit(AuditLog.Record(
            "BrandRequestCreated", nameof(BrandRequest), brandRequest.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        return new BrandRequestResult(ToDto(brandRequest, company.DisplayNameEn), Created: true);
    }

    internal static BrandRequestDto ToDto(BrandRequest request, string companyNameEn) => new(
        request.Id,
        request.NameAr,
        request.NameEn,
        request.LogoFileId,
        request.Website,
        request.Status.ToString(),
        request.CreatedBrandId,
        request.RequestedByCompanyId,
        companyNameEn,
        request.CreatedAt);
}

/// <summary>`POST /vendor/category-requests`. A parent is optional, but the tree stays four deep.</summary>
public sealed record CreateCategoryRequestCommand(
    string NameAr,
    string NameEn,
    Guid? ParentCategoryId,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? IconFileAssetId,
    string? Note) : IRequirePermission, IRequest<CategoryRequestResult>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequestCommand>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.NameAr).NotEmpty().MaximumLength(150);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class CreateCategoryRequestHandler(
    ICatalogGovernanceStore store,
    ICatalogStore catalog,
    ICompanyStore companies,
    IFileAssetStore files,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<CreateCategoryRequestCommand, CategoryRequestResult>
{
    public async Task<CategoryRequestResult> Handle(
        CreateCategoryRequestCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, forWriting: true);
        var now = clock.UtcNow;

        if (request.IconFileAssetId is { } iconId
            && await files.FindOwnedAsync(iconId, caller.UserId, cancellationToken) is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.ParentCategoryId is { } parentId)
        {
            var categories = await catalog.ListCategoriesAsync(cancellationToken);

            if (categories.All(category => category.Id != parentId)
                || Depth(categories, parentId) + 2 > Category.MaximumDepth)
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }
        }

        if (await store.FindCategoryByNameAsync(request.NameAr, request.ParentCategoryId, cancellationToken) is not null
            || await store.FindCategoryByNameAsync(request.NameEn, request.ParentCategoryId, cancellationToken) is not null)
        {
            throw new BusinessRuleException(ErrorCodes.DuplicateCategory);
        }

        if (await store.FindOpenCategoryRequestAsync(
                company.Id, request.ParentCategoryId, request.NameEn, cancellationToken) is { } pending)
        {
            return new CategoryRequestResult(ToDto(pending, company.DisplayNameEn), Created: false);
        }

        var categoryRequest = CategoryRequest.Submit(
            company.Id,
            request.ParentCategoryId,
            request.NameAr,
            request.NameEn,
            request.DescriptionAr,
            request.DescriptionEn,
            request.IconFileAssetId,
            request.Note,
            now);

        await store.AddCategoryRequestAsync(categoryRequest, cancellationToken);
        store.AddAudit(AuditLog.Record(
            "CategoryRequestCreated", nameof(CategoryRequest), categoryRequest.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        return new CategoryRequestResult(ToDto(categoryRequest, company.DisplayNameEn), Created: true);
    }

    /// <summary>Edges from the root to this node; the node itself is level `depth + 1`.</summary>
    internal static int Depth(IReadOnlyList<Category> categories, Guid categoryId)
    {
        var depth = 0;
        var pending = categoryId;
        var seen = new HashSet<Guid>();

        while (seen.Add(pending))
        {
            var node = categories.FirstOrDefault(category => category.Id == pending);

            if (node?.ParentId is not { } parentId)
            {
                break;
            }

            depth++;
            pending = parentId;
        }

        return depth;
    }

    internal static CategoryRequestDto ToDto(CategoryRequest request, string companyNameEn) => new(
        request.Id,
        request.NameAr,
        request.NameEn,
        request.ParentCategoryId,
        request.Status.ToString(),
        request.CreatedCategoryId,
        request.RequestedByCompanyId,
        companyNameEn,
        request.CreatedAt);
}

public sealed record ListBrandRequestsQuery(
    string[] Statuses,
    string? Q,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<BrandRequestDto>>
{
    public string Permission => Permissions.AdminCatalogManage;
}

public sealed class ListBrandRequestsValidator : AbstractValidator<ListBrandRequestsQuery>
{
    public ListBrandRequestsValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleForEach(x => x.Statuses).Must(value => Enum.TryParse<BrandRequestStatus>(value, true, out _))
            .WithMessage("status is not a brand request status.");
    }
}

public sealed class ListBrandRequestsHandler(ICatalogGovernanceStore store)
    : IRequestHandler<ListBrandRequestsQuery, PaginatedResponse<BrandRequestDto>>
{
    public async Task<PaginatedResponse<BrandRequestDto>> Handle(
        ListBrandRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var (items, total) = await store.ListBrandRequestsAsync(
            new BrandRequestFilter(null, request.Statuses, request.Q, request.PageIndex, request.PageSize),
            cancellationToken);

        return new PaginatedResponse<BrandRequestDto>(
            request.PageIndex,
            request.PageSize,
            total,
            items.Select(row => CreateBrandRequestHandler.ToDto(row.Request, row.CompanyNameEn)).ToArray());
    }
}

/// <summary>`POST /admin/brand-requests/:id/approve` (PA-16): approval creates the brand.</summary>
public sealed record ApproveBrandRequestCommand(Guid RequestId) : IRequirePermission, IRequest<BrandRequestDto>
{
    public string Permission => Permissions.AdminCatalogManage;
}

public sealed class ApproveBrandRequestHandler(
    ICatalogGovernanceStore store,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<ApproveBrandRequestCommand, BrandRequestDto>
{
    public async Task<BrandRequestDto> Handle(ApproveBrandRequestCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var brandRequest = await store.FindBrandRequestAsync(request.RequestId, cancellationToken)
            ?? throw new NotFoundException();

        if (!brandRequest.IsPending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (await store.FindBrandByNameAsync(brandRequest.NameAr, cancellationToken) is not null
            || await store.FindBrandByNameAsync(brandRequest.NameEn, cancellationToken) is not null)
        {
            throw new BusinessRuleException(ErrorCodes.DuplicateBrand);
        }

        var slug = await GovernanceSupport.UniqueSlugAsync(store, brandRequest.NameEn, "brand", cancellationToken);
        var brand = Brand.Create(
            slug,
            brandRequest.NameAr,
            brandRequest.NameEn,
            null,
            null,
            brandRequest.LogoFileId,
            isVerified: true,
            now);

        await store.AddBrandAsync(brand, cancellationToken);
        brandRequest.Approve(caller.UserId, brand.Id, now);

        store.AddAudit(AuditLog.Record(
            "BrandRequestApproved", nameof(BrandRequest), brandRequest.Id.ToString(), now, caller.UserId,
            data: $"{{\"brandId\":\"{brand.Id}\"}}"));
        await store.SaveChangesAsync(cancellationToken);

        var companyName = await CompanyNameAsync(companies, brandRequest.RequestedByCompanyId, cancellationToken);

        return CreateBrandRequestHandler.ToDto(brandRequest, companyName);
    }

    internal static async Task<string> CompanyNameAsync(
        ICompanyStore companies,
        Guid companyId,
        CancellationToken cancellationToken) =>
        (await companies.FindByIdAsync(companyId, cancellationToken))?.DisplayNameEn ?? string.Empty;
}

/// <summary>`POST /admin/brand-requests/:id/reject` (PA-17). A reason is mandatory.</summary>
public sealed record RejectBrandRequestCommand(
    Guid RequestId,
    string Reason) : IRequirePermission, IRequest<BrandRequestDto>
{
    public string Permission => Permissions.AdminCatalogManage;
}

public sealed class RejectBrandRequestValidator : AbstractValidator<RejectBrandRequestCommand>
{
    public RejectBrandRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
}

public sealed class RejectBrandRequestHandler(
    ICatalogGovernanceStore store,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<RejectBrandRequestCommand, BrandRequestDto>
{
    public async Task<BrandRequestDto> Handle(RejectBrandRequestCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var brandRequest = await store.FindBrandRequestAsync(request.RequestId, cancellationToken)
            ?? throw new NotFoundException();

        brandRequest.Reject(caller.UserId, request.Reason, now);

        store.AddAudit(AuditLog.Record(
            "BrandRequestRejected", nameof(BrandRequest), brandRequest.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        var companyName = await ApproveBrandRequestHandler.CompanyNameAsync(
            companies, brandRequest.RequestedByCompanyId, cancellationToken);

        return CreateBrandRequestHandler.ToDto(brandRequest, companyName);
    }
}

public sealed record ListCategoryRequestsQuery(
    string[] Statuses,
    string? Q,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<CategoryRequestDto>>
{
    public string Permission => Permissions.AdminCatalogManage;
}

public sealed class ListCategoryRequestsValidator : AbstractValidator<ListCategoryRequestsQuery>
{
    public ListCategoryRequestsValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleForEach(x => x.Statuses).Must(value => Enum.TryParse<CategoryRequestStatus>(value, true, out _))
            .WithMessage("status is not a category request status.");
    }
}

public sealed class ListCategoryRequestsHandler(ICatalogGovernanceStore store)
    : IRequestHandler<ListCategoryRequestsQuery, PaginatedResponse<CategoryRequestDto>>
{
    public async Task<PaginatedResponse<CategoryRequestDto>> Handle(
        ListCategoryRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var (items, total) = await store.ListCategoryRequestsAsync(
            new CategoryRequestFilter(null, request.Statuses, request.Q, request.PageIndex, request.PageSize),
            cancellationToken);

        return new PaginatedResponse<CategoryRequestDto>(
            request.PageIndex,
            request.PageSize,
            total,
            items.Select(row => CreateCategoryRequestHandler.ToDto(row.Request, row.CompanyNameEn)).ToArray());
    }
}

/// <summary>`POST /admin/category-requests/:id/approve` (PA-19): approval creates the category.</summary>
public sealed record ApproveCategoryRequestCommand(Guid RequestId) : IRequirePermission, IRequest<CategoryRequestDto>
{
    public string Permission => Permissions.AdminCatalogManage;
}

public sealed class ApproveCategoryRequestHandler(
    ICatalogGovernanceStore store,
    ICatalogStore catalog,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<ApproveCategoryRequestCommand, CategoryRequestDto>
{
    public async Task<CategoryRequestDto> Handle(
        ApproveCategoryRequestCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var categoryRequest = await store.FindCategoryRequestAsync(request.RequestId, cancellationToken)
            ?? throw new NotFoundException();

        if (!categoryRequest.IsPending)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (categoryRequest.ParentCategoryId is { } parentId)
        {
            var categories = await catalog.ListCategoriesAsync(cancellationToken);

            if (categories.All(category => category.Id != parentId)
                || CreateCategoryRequestHandler.Depth(categories, parentId) + 2 > Category.MaximumDepth)
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }
        }

        if (await store.FindCategoryByNameAsync(categoryRequest.NameAr, categoryRequest.ParentCategoryId, cancellationToken) is not null
            || await store.FindCategoryByNameAsync(categoryRequest.NameEn, categoryRequest.ParentCategoryId, cancellationToken) is not null)
        {
            throw new BusinessRuleException(ErrorCodes.DuplicateCategory);
        }

        var slug = await GovernanceSupport.UniqueSlugAsync(store, categoryRequest.NameEn, "category", cancellationToken);
        var category = Category.Create(
            categoryRequest.ParentCategoryId,
            slug,
            categoryRequest.NameAr,
            categoryRequest.NameEn,
            categoryRequest.DescriptionAr,
            categoryRequest.DescriptionEn,
            categoryRequest.IconFileId,
            sortOrder: 0,
            now);

        await store.AddCategoryAsync(category, cancellationToken);
        categoryRequest.Approve(caller.UserId, category.Id, now);

        store.AddAudit(AuditLog.Record(
            "CategoryRequestApproved", nameof(CategoryRequest), categoryRequest.Id.ToString(), now, caller.UserId,
            data: $"{{\"categoryId\":\"{category.Id}\"}}"));
        await store.SaveChangesAsync(cancellationToken);

        var companyName = await ApproveBrandRequestHandler.CompanyNameAsync(
            companies, categoryRequest.RequestedByCompanyId, cancellationToken);

        return CreateCategoryRequestHandler.ToDto(categoryRequest, companyName);
    }
}

/// <summary>`POST /admin/category-requests/:id/reject` (PA-20).</summary>
public sealed record RejectCategoryRequestCommand(
    Guid RequestId,
    string Reason) : IRequirePermission, IRequest<CategoryRequestDto>
{
    public string Permission => Permissions.AdminCatalogManage;
}

public sealed class RejectCategoryRequestValidator : AbstractValidator<RejectCategoryRequestCommand>
{
    public RejectCategoryRequestValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
}

public sealed class RejectCategoryRequestHandler(
    ICatalogGovernanceStore store,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<RejectCategoryRequestCommand, CategoryRequestDto>
{
    public async Task<CategoryRequestDto> Handle(
        RejectCategoryRequestCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var categoryRequest = await store.FindCategoryRequestAsync(request.RequestId, cancellationToken)
            ?? throw new NotFoundException();

        categoryRequest.Reject(caller.UserId, request.Reason, now);

        store.AddAudit(AuditLog.Record(
            "CategoryRequestRejected", nameof(CategoryRequest), categoryRequest.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        var companyName = await ApproveBrandRequestHandler.CompanyNameAsync(
            companies, categoryRequest.RequestedByCompanyId, cancellationToken);

        return CreateCategoryRequestHandler.ToDto(categoryRequest, companyName);
    }
}
