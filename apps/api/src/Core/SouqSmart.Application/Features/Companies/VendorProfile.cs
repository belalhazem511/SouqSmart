using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Companies;

/// <summary>
/// `GET /vendor/profile`. The company comes from the session membership, never from the
/// request (INV-03). Readable in every state, including rejected and suspended.
/// </summary>
public sealed record GetVendorProfileQuery : IRequirePermission, IRequest<VendorCompanyDto>
{
    public string Permission => Permissions.VendorProfileRead;
}

public sealed class GetVendorProfileHandler(
    ICompanyStore store,
    ICallerContextAccessor callerAccessor) : IRequestHandler<GetVendorProfileQuery, VendorCompanyDto>
{
    public async Task<VendorCompanyDto> Handle(GetVendorProfileQuery request, CancellationToken cancellationToken)
    {
        var companyId = callerAccessor.Caller!.RequireActiveCompanyId();

        var company = await store.FindByIdAsync(companyId, cancellationToken)
            ?? throw new NotFoundException();

        return await CompanyReader.LoadAsync(store, company, cancellationToken);
    }
}

/// <summary>
/// `PATCH /vendor/profile`. Owner or manager only. Locked while `PendingReview`, because a
/// reviewer must never approve a moving target. Suspended or archived answers
/// `403 COMPANY_NOT_ACTIVE`; the vendor can still read the profile to see why.
/// </summary>
public sealed record UpdateVendorProfileCommand(
    string? NameAr,
    string? NameEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? LogoFileAssetId,
    Guid? CoverFileAssetId,
    string? Phone,
    string? Email,
    string? Website,
    string? WorkingHours,
    string? Governorate,
    string? City,
    string? AddressLine1,
    Guid? CompanyTypeId) : IRequirePermission, IRequest<VendorCompanyDto>
{
    public string Permission => Permissions.VendorProfileWrite;
}

public sealed class UpdateVendorProfileValidator : AbstractValidator<UpdateVendorProfileCommand>
{
    public UpdateVendorProfileValidator()
    {
        When(x => x.NameAr is not null, () => RuleFor(x => x.NameAr!).NotEmpty().MaximumLength(200));
        When(x => x.NameEn is not null, () => RuleFor(x => x.NameEn!).NotEmpty().MaximumLength(200));
        When(x => x.Phone is not null, () => RuleFor(x => x.Phone!).NotEmpty().MaximumLength(32));
        When(x => x.Email is not null, () => RuleFor(x => x.Email!).EmailAddress().MaximumLength(320));
        When(x => x.Website is not null, () => RuleFor(x => x.Website!).MaximumLength(300));
        When(x => x.DescriptionAr is not null, () => RuleFor(x => x.DescriptionAr!).MaximumLength(4000));
        When(x => x.DescriptionEn is not null, () => RuleFor(x => x.DescriptionEn!).MaximumLength(4000));
    }
}

public sealed class UpdateVendorProfileHandler(
    ICompanyStore store,
    IFileAssetStore files,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<UpdateVendorProfileCommand, VendorCompanyDto>
{
    public async Task<VendorCompanyDto> Handle(UpdateVendorProfileCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var companyId = caller.RequireActiveCompanyId();

        if (caller.CompanyRole is not (CompanyMembershipRole.Owner or CompanyMembershipRole.Manager))
        {
            throw new ForbiddenException();
        }

        var company = await store.FindByIdAsync(companyId, cancellationToken)
            ?? throw new NotFoundException();

        if (company.Status is CompanyStatus.Suspended or CompanyStatus.Archived)
        {
            throw new BusinessRuleException(ErrorCodes.CompanyNotActive);
        }

        // A file id from the request is only accepted when the caller owns it.
        if (request.LogoFileAssetId is not null
            && await files.FindOwnedAsync(request.LogoFileAssetId.Value, caller.UserId, cancellationToken) is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (request.CoverFileAssetId is not null
            && await files.FindOwnedAsync(request.CoverFileAssetId.Value, caller.UserId, cancellationToken) is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var now = clock.UtcNow;

        company.UpdateProfile(
            request.NameAr ?? company.DisplayNameAr,
            request.NameEn ?? company.DisplayNameEn,
            request.DescriptionAr ?? company.DescriptionAr,
            request.DescriptionEn ?? company.DescriptionEn,
            request.Phone ?? company.Phone,
            request.Email ?? company.Email,
            request.Website ?? company.Website,
            request.WorkingHours ?? company.WorkingHours,
            request.Governorate ?? company.AddressGovernorate,
            request.City ?? company.AddressCity,
            request.AddressLine1 ?? company.AddressLine1,
            request.LogoFileAssetId,
            request.CoverFileAssetId,
            request.CompanyTypeId,
            now);

        store.AddAudit(AuditLog.Record("CompanyProfileUpdated", nameof(Company), company.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        return await CompanyReader.LoadAsync(store, company, cancellationToken);
    }
}

/// <summary>Shared read of the vendor view: company, documents, application state.</summary>
internal static class CompanyReader
{
    public static async Task<VendorCompanyDto> LoadAsync(
        ICompanyStore store,
        Company company,
        CancellationToken cancellationToken)
    {
        var documents = await store.ListDocumentsAsync(company.Id, cancellationToken);
        var areas = await store.ListServiceAreasAsync(company.Id, cancellationToken);
        var missing = CompanyMapping.MissingDocumentTypes(documents);
        var openReview = await store.FindOpenReviewAsync(company.Id, cancellationToken);

        var application = new ApplicationStatusDto(
            company.Id,
            company.Status.ToString(),
            company.SubmittedAt,
            company.ReviewedAt,
            company.RejectionReasonAr ?? openReview?.NoteAr,
            company.RejectionReasonEn ?? openReview?.NoteEn,
            Company.RequiredDocuments.Select(type => type.ToString()).ToArray(),
            missing,
            CompanyMapping.NextActionFor(company.Status, missing.Count > 0));

        return new VendorCompanyDto(
            company.ToDetail([], areas.Where(area => area.IsActive).Select(area => AreaLabel(area)).ToArray()),
            application,
            documents.Select(document => document.ToDto()).ToArray(),
            areas.Select(AreaLabel).ToArray(),
            company.SellingPaused);
    }

    private static string AreaLabel(ServiceArea area) =>
        string.IsNullOrEmpty(area.City) ? area.Governorate : $"{area.Governorate}/{area.City}";
}
