using System.Globalization;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Companies;

/// <summary>`GET /admin/companies`. Every status is visible, including archived rows.</summary>
public sealed record ListAdminCompaniesQuery(
    IReadOnlyCollection<string> Statuses,
    Guid? CompanyTypeId,
    string? Query,
    bool AwaitingReview,
    string Sort,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<AdminCompanyDto>>
{
    public string Permission => Permissions.AdminCompaniesReview;
}

public sealed class ListAdminCompaniesValidator : AbstractValidator<ListAdminCompaniesQuery>
{
    private static readonly string[] Sorts = ["submittedAt", "createdAt", "name", "status"];

    public ListAdminCompaniesValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Sort).Must(value => Sorts.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("sort must be submittedAt, createdAt, name or status.");
        RuleForEach(x => x.Statuses).Must(value => Enum.TryParse<CompanyStatus>(value, true, out _))
            .WithMessage("status is not a company status.");
    }
}

public sealed class ListAdminCompaniesHandler(ICompanyStore store)
    : IRequestHandler<ListAdminCompaniesQuery, PaginatedResponse<AdminCompanyDto>>
{
    public async Task<PaginatedResponse<AdminCompanyDto>> Handle(
        ListAdminCompaniesQuery request,
        CancellationToken cancellationToken)
    {
        var (items, total) = await store.ListForAdminAsync(
            new AdminCompanyFilter(
                request.Statuses,
                request.CompanyTypeId,
                request.Query,
                request.AwaitingReview,
                request.Sort,
                request.PageIndex,
                request.PageSize),
            cancellationToken);

        var rows = new List<AdminCompanyDto>(items.Count);

        foreach (var company in items)
        {
            var documents = await store.ListDocumentsAsync(company.Id, cancellationToken);
            rows.Add(company.ToAdminDto(documents));
        }

        return new PaginatedResponse<AdminCompanyDto>(request.PageIndex, request.PageSize, total, rows);
    }
}

/// <summary>
/// `POST /admin/companies`. Creates a `Draft` and its owner. It deliberately cannot approve:
/// an admin-created company walks the same document and review path (no privileged bypass).
/// </summary>
public sealed record CreateCompanyCommand(
    string NameAr,
    string NameEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid CompanyTypeId,
    string Email,
    string Phone,
    string? Website,
    string? TaxRegistrationNumber,
    string? CommercialRegisterNumber,
    Guid OwnerUserId,
    bool? SkipApplication) : IRequirePermission, IRequest<AdminCompanyDto>
{
    public string Permission => Permissions.AdminCompaniesWrite;
}

public sealed class CreateCompanyValidator : AbstractValidator<CreateCompanyCommand>
{
    public CreateCompanyValidator()
    {
        RuleFor(x => x.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.CompanyTypeId).NotEmpty();
        RuleFor(x => x.OwnerUserId).NotEmpty();
        RuleFor(x => x.SkipApplication).Must(value => value is null or false)
            .WithMessage("skipApplication must be false: this route cannot approve a company.");
    }
}

public sealed class CreateCompanyHandler(
    ICompanyStore store,
    IIdentityStore identity,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<CreateCompanyCommand, AdminCompanyDto>
{
    public async Task<AdminCompanyDto> Handle(CreateCompanyCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        if (await store.FindCompanyTypeAsync(request.CompanyTypeId, cancellationToken) is null)
        {
            throw new NotFoundException();
        }

        var owner = await identity.FindUserByIdAsync(request.OwnerUserId, cancellationToken)
            ?? throw new NotFoundException();

        if (await store.UserOwnsCompanyAsync(owner.Id, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.OwnerAlreadyExists);
        }

        var company = Company.CreateDraft(
            Slugify(request.NameEn),
            request.NameAr,
            request.NameEn,
            request.NameAr,
            request.NameEn,
            request.CompanyTypeId,
            request.Email.Trim().ToLowerInvariant(),
            request.Phone.Trim(),
            request.TaxRegistrationNumber,
            request.CommercialRegisterNumber,
            now);

        if (!string.IsNullOrWhiteSpace(request.DescriptionAr))
        {
            company.UpdateProfile(company.DisplayNameAr, company.DisplayNameEn,
                request.DescriptionAr, request.DescriptionEn, company.Phone, company.Email,
                request.Website, null, null, null, null, null, null, null, now);
        }

        await store.AddCompanyAsync(company, cancellationToken);
        await store.AddMembershipAsync(CompanyMembership.Owner(company.Id, owner.Id, now), cancellationToken);

        // The owner needs the role as well: the permission set is role based, the company
        // context only unlocks the vendor capabilities (see Permissions).
        await identity.EnsureRoleAsync(owner.Id, RoleCodes.Vendor, now, cancellationToken);

        store.AddAudit(AuditLog.Record("CompanyCreatedByAdmin", nameof(Company), company.Id.ToString(), now,
            caller.UserId, data: $"{{\"ownerUserId\":\"{owner.Id}\"}}"));
        await store.SaveChangesAsync(cancellationToken);

        return company.ToAdminDto([]);
    }

    /// <summary>URL-safe slug. A duplicate is refused by the unique index, never overwritten.</summary>
    internal static string Slugify(string name)
    {
        var buffer = new System.Text.StringBuilder(name.Length);

        foreach (var character in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character) && character < 128)
            {
                buffer.Append(character);
            }
            else if (buffer.Length > 0 && buffer[^1] != '-')
            {
                buffer.Append('-');
            }
        }

        var slug = buffer.ToString().Trim('-');

        if (slug.Length == 0)
        {
            slug = "company";
        }

        return $"{slug[..Math.Min(slug.Length, 140)]}-{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)[..6]}";
    }
}

/// <summary>
/// `POST /admin/companies/:id/approve`. Only `PendingReview`, only with the required documents
/// (`DOCUMENT_REQUIRED`), and every accepted document must be pending or already verified.
/// </summary>
public sealed record ApproveCompanyCommand(
    Guid CompanyId,
    string? Note,
    IReadOnlyCollection<Guid>? AcceptedDocuments) : IRequirePermission, IRequest<AdminCompanyDto>
{
    public string Permission => Permissions.AdminCompaniesWrite;
}

public sealed class ApproveCompanyHandler(
    ICompanyStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<ApproveCompanyCommand, AdminCompanyDto>
{
    public async Task<AdminCompanyDto> Handle(ApproveCompanyCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var company = await store.FindByIdAsync(request.CompanyId, cancellationToken)
            ?? throw new NotFoundException();

        var documents = await store.ListDocumentsAsync(company.Id, cancellationToken);

        if (CompanyMapping.MissingDocumentTypes(documents).Count > 0)
        {
            throw new BusinessRuleException(ErrorCodes.DocumentRequired);
        }

        company.Approve(caller.UserId, now);

        var review = await store.FindOpenReviewAsync(company.Id, cancellationToken);

        if (review is not null)
        {
            review.Approve(caller.UserId, now, request.Note, request.Note);
        }

        var accepted = request.AcceptedDocuments ?? [];

        foreach (var document in documents.Where(document => document.IsUsable))
        {
            if (accepted.Count == 0 || accepted.Contains(document.Id))
            {
                document.MarkVerified(caller.UserId, now);
            }
        }

        await NotifyOwnersAsync(store, company, now,
            "CompanyApproved",
            "تم اعتماد شركتك",
            "Your company was approved",
            "تم اعتماد شركتك. يمكنك البدء في البيع.",
            "Your company is approved. You can start selling.");

        store.AddAudit(AuditLog.Record("CompanyApproved", nameof(Company), company.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        return company.ToAdminDto(documents);
    }

    internal static async Task NotifyOwnersAsync(
        ICompanyStore store,
        Company company,
        DateTimeOffset now,
        string type,
        string titleAr,
        string titleEn,
        string bodyAr,
        string bodyEn)
    {
        var memberships = await store.ListMembershipsOfCompanyAsync(company.Id, default);

        foreach (var membership in memberships.Where(membership => membership.IsOwner))
        {
            store.AddNotification(Notification.Create(
                membership.UserAccountId, type, titleAr, titleEn, bodyAr, bodyEn, now));
        }
    }
}

/// <summary>`POST /admin/companies/:id/reject`. Both reason languages are required.</summary>
public sealed record RejectCompanyCommand(
    Guid CompanyId,
    string ReasonCode,
    string ReasonAr,
    string ReasonEn,
    bool? AllowResubmit) : IRequirePermission, IRequest<AdminCompanyDto>
{
    public string Permission => Permissions.AdminCompaniesWrite;
}

public sealed class RejectCompanyValidator : AbstractValidator<RejectCompanyCommand>
{
    public RejectCompanyValidator()
    {
        RuleFor(x => x.ReasonCode).NotEmpty()
            .Must(value => Enum.TryParse<CompanyRejectionReason>(value, true, out _))
            .WithMessage("reasonCode is not in the closed set.");
        RuleFor(x => x.ReasonAr).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ReasonEn).NotEmpty().MaximumLength(500);
    }
}

public sealed class RejectCompanyHandler(
    ICompanyStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<RejectCompanyCommand, AdminCompanyDto>
{
    public async Task<AdminCompanyDto> Handle(RejectCompanyCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;

        var company = await store.FindByIdAsync(request.CompanyId, cancellationToken)
            ?? throw new NotFoundException();

        var reasonCode = Enum.Parse<CompanyRejectionReason>(request.ReasonCode, true);

        company.Reject(caller.UserId, reasonCode, request.ReasonAr, request.ReasonEn, now);

        var review = await store.FindOpenReviewAsync(company.Id, cancellationToken);
        review?.Reject(caller.UserId, now, reasonCode, request.ReasonAr, request.ReasonEn);

        await ApproveCompanyHandler.NotifyOwnersAsync(store, company, now,
            "CompanyRejected",
            "تم رفض طلب شركتك",
            "Your company application was rejected",
            request.ReasonAr,
            request.ReasonEn);

        store.AddAudit(AuditLog.Record("CompanyRejected", nameof(Company), company.Id.ToString(), now, caller.UserId,
            data: $"{{\"reasonCode\":\"{reasonCode}\"}}"));
        await store.SaveChangesAsync(cancellationToken);

        return company.ToAdminDto(await store.ListDocumentsAsync(company.Id, cancellationToken));
    }
}

/// <summary>
/// `PATCH /admin/companies/:id/status`. `Suspend` needs an admin; `Reinstate` and `Archive`
/// need a super admin, as the contract states.
/// </summary>
public sealed record SetCompanyStatusCommand(
    Guid CompanyId,
    string Action,
    string Reason,
    bool? NotifyVendor) : IRequirePermission, IRequest<AdminCompanyDto>
{
    public string Permission => Permissions.AdminCompaniesManage;
}

public sealed class SetCompanyStatusValidator : AbstractValidator<SetCompanyStatusCommand>
{
    public SetCompanyStatusValidator()
    {
        RuleFor(x => x.Action).NotEmpty()
            .Must(value => Enum.TryParse<CompanyStatusAction>(value, true, out _))
            .WithMessage("action must be Suspend, Reinstate or Archive.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public sealed class SetCompanyStatusHandler(
    ICompanyStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<SetCompanyStatusCommand, AdminCompanyDto>
{
    public async Task<AdminCompanyDto> Handle(SetCompanyStatusCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller!;
        var now = clock.UtcNow;
        var action = Enum.Parse<CompanyStatusAction>(request.Action, true);

        if (action is CompanyStatusAction.Reinstate or CompanyStatusAction.Archive
            && !caller.IsInRole(RoleCodes.SuperAdmin))
        {
            throw new ForbiddenException();
        }

        var company = await store.FindByIdAsync(request.CompanyId, cancellationToken)
            ?? throw new NotFoundException();

        switch (action)
        {
            case CompanyStatusAction.Suspend:
                company.Suspend(now);
                break;
            case CompanyStatusAction.Reinstate:
                company.Reinstate(now);
                break;
            default:
                company.Archive(now);
                break;
        }

        if (request.NotifyVendor ?? true)
        {
            await ApproveCompanyHandler.NotifyOwnersAsync(store, company, now,
                $"Company{action}",
                "تغيّر حالة شركتك",
                "Your company status changed",
                $"الحالة الجديدة: {company.Status}.",
                $"New status: {company.Status}.");
        }

        store.AddAudit(AuditLog.Record($"Company{action}", nameof(Company), company.Id.ToString(), now,
            caller.UserId, data: $"{{\"reason\":\"{request.Reason.Replace("\"", "'")}\"}}"));
        await store.SaveChangesAsync(cancellationToken);

        return company.ToAdminDto(await store.ListDocumentsAsync(company.Id, cancellationToken));
    }
}
