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
/// `POST /vendor/documents`. The file must already belong to the same company and carry the
/// `CompanyDocument` purpose, so a vendor cannot attach another vendor's upload.
/// </summary>
public sealed record SubmitCompanyDocumentCommand(
    string Type,
    Guid FileAssetId,
    DateOnly? ExpiresAt) : IRequirePermission, IRequest<DocumentDto>
{
    public string Permission => Permissions.VendorDocumentSubmit;
}

public sealed class SubmitCompanyDocumentValidator : AbstractValidator<SubmitCompanyDocumentCommand>
{
    public SubmitCompanyDocumentValidator()
    {
        RuleFor(x => x.Type).NotEmpty()
            .Must(value => Enum.TryParse<CompanyDocumentType>(value, true, out _))
            .WithMessage("type is not a company document type.");
        RuleFor(x => x.FileAssetId).NotEmpty();
    }
}

public sealed class SubmitCompanyDocumentHandler(
    ICompanyStore store,
    IFileAssetStore files,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<SubmitCompanyDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(SubmitCompanyDocumentCommand request, CancellationToken cancellationToken)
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

        if (!await files.IsCompanyDocumentOfAsync(request.FileAssetId, companyId, cancellationToken))
        {
            // A file of another company or another purpose is a validation failure, not a hint
            // that it exists somewhere else.
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var type = Enum.Parse<CompanyDocumentType>(request.Type, true);
        var documents = await store.ListDocumentsAsync(companyId, cancellationToken);

        var existing = documents.FirstOrDefault(document =>
            document.DocumentType == type && document.FileAssetId == request.FileAssetId);

        if (existing is not null)
        {
            return existing.ToDto();
        }

        var now = clock.UtcNow;
        var document = CompanyDocument.Submit(companyId, request.FileAssetId, type, now, request.ExpiresAt);

        await store.AddDocumentAsync(document, cancellationToken);
        store.AddAudit(AuditLog.Record("CompanyDocumentSubmitted", nameof(CompanyDocument),
            document.Id.ToString(), now, caller.UserId, data: $"{{\"companyId\":\"{companyId}\"}}"));
        await store.SaveChangesAsync(cancellationToken);

        return document.ToDto();
    }
}

/// <summary>
/// `POST /vendor/application`. Owner only. `Rejected → PendingReview` is **not** a legal single
/// step (A-1): the vendor must reopen first, then submit.
/// </summary>
public sealed record SubmitCompanyApplicationCommand(bool ConfirmAccuracy) : IRequirePermission, IRequest<ApplicationStatusDto>
{
    public string Permission => Permissions.VendorApplicationSubmit;
}

public sealed class SubmitCompanyApplicationValidator : AbstractValidator<SubmitCompanyApplicationCommand>
{
    public SubmitCompanyApplicationValidator() =>
        RuleFor(x => x.ConfirmAccuracy).Equal(true).WithMessage("confirmAccuracy must be true.");
}

public sealed class SubmitCompanyApplicationHandler(
    ICompanyStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<SubmitCompanyApplicationCommand, ApplicationStatusDto>
{
    public async Task<ApplicationStatusDto> Handle(SubmitCompanyApplicationCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var companyId = caller.RequireActiveCompanyId();

        var company = await store.FindByIdAsync(companyId, cancellationToken)
            ?? throw new NotFoundException();

        var now = clock.UtcNow;
        var documents = await store.ListDocumentsAsync(companyId, cancellationToken);
        var missing = CompanyMapping.MissingDocumentTypes(documents);

        if (company.Status == CompanyStatus.PendingReview)
        {
            // Idempotent: the application is already in review, do not open a second revision.
            throw new BusinessRuleException(ErrorCodes.ApplicationAlreadySubmitted);
        }

        // The state machine answers first: submitting a rejected or approved company is a
        // transition error, not a document error.
        if (company.Status is not (CompanyStatus.Draft or CompanyStatus.ChangesRequested))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (missing.Count > 0)
        {
            throw new BusinessRuleException(ErrorCodes.DocumentRequired);
        }

        company.Submit(now);

        var revision = await store.CountReviewsAsync(companyId, cancellationToken) + 1;
        await store.AddReviewAsync(CompanyApprovalReview.Open(companyId, revision, now), cancellationToken);

        store.AddAudit(AuditLog.Record("CompanyApplicationSubmitted", nameof(Company), company.Id.ToString(),
            now, caller.UserId, data: $"{{\"revision\":{revision}}}"));
        await store.SaveChangesAsync(cancellationToken);

        return await BuildStatusAsync(store, company, cancellationToken);
    }

    internal static async Task<ApplicationStatusDto> BuildStatusAsync(
        ICompanyStore store,
        Company company,
        CancellationToken cancellationToken)
    {
        var documents = await store.ListDocumentsAsync(company.Id, cancellationToken);
        var missing = CompanyMapping.MissingDocumentTypes(documents);
        var openReview = await store.FindOpenReviewAsync(company.Id, cancellationToken);

        return new ApplicationStatusDto(
            company.Id,
            company.Status.ToString(),
            company.SubmittedAt,
            company.ReviewedAt,
            company.RejectionReasonAr ?? openReview?.NoteAr,
            company.RejectionReasonEn ?? openReview?.NoteEn,
            Company.RequiredDocuments.Select(type => type.ToString()).ToArray(),
            missing,
            CompanyMapping.NextActionFor(company.Status, missing.Count > 0));
    }
}

/// <summary>
/// `POST /vendor/application/reopen` (accepted PA-03). `Rejected → Draft`, one transition,
/// so the vendor can edit and submit again without an implicit double transition (A-1).
/// </summary>
public sealed record ReopenCompanyApplicationCommand : IRequirePermission, IRequest<ApplicationStatusDto>
{
    public string Permission => Permissions.VendorApplicationSubmit;
}

public sealed class ReopenCompanyApplicationHandler(
    ICompanyStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<ReopenCompanyApplicationCommand, ApplicationStatusDto>
{
    public async Task<ApplicationStatusDto> Handle(
        ReopenCompanyApplicationCommand request,
        CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var companyId = caller.RequireActiveCompanyId();

        var company = await store.FindByIdAsync(companyId, cancellationToken)
            ?? throw new NotFoundException();

        var now = clock.UtcNow;

        company.Reopen(now);

        store.AddAudit(AuditLog.Record("CompanyApplicationReopened", nameof(Company), company.Id.ToString(),
            now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        return await SubmitCompanyApplicationHandler.BuildStatusAsync(store, company, cancellationToken);
    }
}
