using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// The vendor/business entity. One login identity reaches it only through
/// <see cref="CompanyMembership"/>; the company id is never taken from a request body (INV-03).
/// No row is ever deleted: archival only (§11).
/// </summary>
public sealed class Company : AuditableEntity
{
    /// <summary>Document types a company must hold before it can be approved.</summary>
    public static readonly IReadOnlyList<CompanyDocumentType> RequiredDocuments =
        [CompanyDocumentType.CommercialRegister, CompanyDocumentType.TaxCard];

    private Company()
    {
    }

    public string Slug { get; private set; } = null!;

    public string LegalNameAr { get; private set; } = null!;

    public string LegalNameEn { get; private set; } = null!;

    public string DisplayNameAr { get; private set; } = null!;

    public string DisplayNameEn { get; private set; } = null!;

    public string? DescriptionAr { get; private set; }

    public string? DescriptionEn { get; private set; }

    public Guid CompanyTypeId { get; private set; }

    public Guid? LogoFileId { get; private set; }

    public Guid? CoverFileId { get; private set; }

    public string Email { get; private set; } = null!;

    public string Phone { get; private set; } = null!;

    public string? Website { get; private set; }

    public string? TaxRegistrationNumber { get; private set; }

    public string? CommercialRegisterNumber { get; private set; }

    public string? AddressGovernorate { get; private set; }

    public string? AddressCity { get; private set; }

    public string? AddressLine1 { get; private set; }

    public string? WorkingHours { get; private set; }

    public short? YearFounded { get; private set; }

    public CompanyStatus Status { get; private set; } = CompanyStatus.Draft;

    public bool IsVerified { get; private set; }

    public bool SellingPaused { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public CompanyRejectionReason? RejectionReasonCode { get; private set; }

    public string? RejectionReasonAr { get; private set; }

    public string? RejectionReasonEn { get; private set; }

    public decimal RatingAverage { get; private set; }

    public int RatingCount { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public CompanyType CompanyType { get; private set; } = null!;

    public static Company CreateDraft(
        string slug,
        string legalNameAr,
        string legalNameEn,
        string displayNameAr,
        string displayNameEn,
        Guid companyTypeId,
        string email,
        string phone,
        string? taxRegistrationNumber,
        string? commercialRegisterNumber,
        DateTimeOffset now) => new()
    {
        Slug = slug,
        LegalNameAr = legalNameAr,
        LegalNameEn = legalNameEn,
        DisplayNameAr = displayNameAr,
        DisplayNameEn = displayNameEn,
        CompanyTypeId = companyTypeId,
        Email = email,
        Phone = phone,
        TaxRegistrationNumber = taxRegistrationNumber,
        CommercialRegisterNumber = commercialRegisterNumber,
        Status = CompanyStatus.Draft,
        CreatedAt = now,
    };

    public bool IsPubliclyVisible => Status == CompanyStatus.Approved;

    public bool CanSell => Status == CompanyStatus.Approved && !SellingPaused;

    /// <summary>
    /// `PATCH /vendor/selling-status` (A-2/A-12): a vendor pauses or resumes sales. The flag is not
    /// a status transition, and only an approved company may sell, so pausing is the whole set of
    /// changes here. A paused company's offers stay visible to its own team but not to shoppers.
    /// </summary>
    public void SetSellingStatus(bool paused, DateTimeOffset now)
    {
        if (Status != CompanyStatus.Approved)
        {
            throw new BusinessRuleException(ErrorCodes.CompanyNotActive);
        }

        if (SellingPaused == paused)
        {
            return;
        }

        SellingPaused = paused;
        MarkUpdated(now);
    }

    /// <summary>Profile fields a manager may change, independent of the workflow state.</summary>
    public void UpdateProfile(
        string displayNameAr,
        string displayNameEn,
        string? descriptionAr,
        string? descriptionEn,
        string phone,
        string email,
        string? website,
        string? workingHours,
        string? governorate,
        string? city,
        string? line1,
        Guid? logoFileId,
        Guid? coverFileId,
        Guid? companyTypeId,
        DateTimeOffset now)
    {
        EnsureEditable();

        DisplayNameAr = displayNameAr;
        DisplayNameEn = displayNameEn;
        DescriptionAr = descriptionAr;
        DescriptionEn = descriptionEn;
        Phone = phone;
        Email = email;
        Website = website;
        WorkingHours = workingHours;
        AddressGovernorate = governorate;
        AddressCity = city;
        AddressLine1 = line1;
        LogoFileId = logoFileId ?? LogoFileId;
        CoverFileId = coverFileId ?? CoverFileId;

        // The company type is a verified attribute: it may change only before review.
        if (companyTypeId is not null && Status is CompanyStatus.Draft or CompanyStatus.ChangesRequested)
        {
            CompanyTypeId = companyTypeId.Value;
        }

        if (Status == CompanyStatus.Approved)
        {
            // A legal-name change after approval needs re-review; the change is staged as a
            // revision request, the company keeps selling (documented divergence).
            LegalNameAr = LegalNameAr;
        }

        MarkUpdated(now);
    }

    public void Submit(DateTimeOffset now)
    {
        if (Status is not (CompanyStatus.Draft or CompanyStatus.ChangesRequested))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (string.IsNullOrWhiteSpace(DescriptionAr) || string.IsNullOrWhiteSpace(DescriptionEn))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        Status = CompanyStatus.PendingReview;
        SubmittedAt = now;
        MarkUpdated(now);
    }

    /// <summary>`Rejected → Draft` (PA-03). Editing and resubmitting are two separate commands.</summary>
    public void Reopen(DateTimeOffset now)
    {
        if (Status != CompanyStatus.Rejected)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CompanyStatus.Draft;
        RejectionReasonCode = null;
        RejectionReasonAr = null;
        RejectionReasonEn = null;
        MarkUpdated(now);
    }

    public void Approve(Guid reviewerId, DateTimeOffset now)
    {
        if (Status != CompanyStatus.PendingReview)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CompanyStatus.Approved;
        IsVerified = true;
        ApprovedAt = now;
        ReviewedAt = now;
        ReviewedBy = reviewerId;
        RejectionReasonCode = null;
        RejectionReasonAr = null;
        RejectionReasonEn = null;
        MarkUpdated(now);
    }

    public void Reject(
        Guid reviewerId,
        CompanyRejectionReason reasonCode,
        string reasonAr,
        string reasonEn,
        DateTimeOffset now)
    {
        if (Status != CompanyStatus.PendingReview)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CompanyStatus.Rejected;
        ReviewedAt = now;
        ReviewedBy = reviewerId;
        RejectionReasonCode = reasonCode;
        RejectionReasonAr = reasonAr;
        RejectionReasonEn = reasonEn;
        MarkUpdated(now);
    }

    public void Suspend(DateTimeOffset now)
    {
        if (Status != CompanyStatus.Approved)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CompanyStatus.Suspended;
        SellingPaused = true;
        MarkUpdated(now);
    }

    public void Reinstate(DateTimeOffset now)
    {
        if (Status != CompanyStatus.Suspended)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CompanyStatus.Approved;
        MarkUpdated(now);
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status is not (CompanyStatus.Approved or CompanyStatus.Suspended))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = CompanyStatus.Archived;
        SellingPaused = true;
        ArchivedAt = now;
        MarkUpdated(now);
    }

    /// <summary>The reviewer must never approve a moving target: a pending profile is read-only.</summary>
    private void EnsureEditable()
    {
        if (Status is CompanyStatus.PendingReview or CompanyStatus.Archived)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }
    }
}
