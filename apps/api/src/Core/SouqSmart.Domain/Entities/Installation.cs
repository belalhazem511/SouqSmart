using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A platform, company or independent service provider. Company providers may reuse `ServiceArea`;
/// independent providers store governorate coverage as a JSON array. `UserId` links an
/// authenticated ServiceProvider account to its provider row (needed by the provider routes).
/// </summary>
public sealed class ServiceProvider : AuditableEntity
{
    private ServiceProvider() { }

    public Guid? UserId { get; private set; }
    public string NameAr { get; private set; } = string.Empty;
    public string NameEn { get; private set; } = string.Empty;
    public ServiceProviderType Type { get; private set; } = ServiceProviderType.Independent;
    public Guid? CompanyId { get; private set; }
    public string ContactEmail { get; private set; } = string.Empty;
    public string ContactPhone { get; private set; } = string.Empty;
    public string CoverageGovernorates { get; private set; } = "[]";
    public bool IsVerified { get; private set; }
    public ServiceProviderStatus Status { get; private set; } = ServiceProviderStatus.Pending;
    public decimal RatingAverage { get; private set; }
    public int RatingCount { get; private set; }

    public static ServiceProvider Create(
        string nameAr,
        string nameEn,
        ServiceProviderType type,
        Guid? companyId,
        string contactEmail,
        string contactPhone,
        string coverageGovernorates,
        DateTimeOffset now,
        Guid? userId = null,
        bool verified = false,
        ServiceProviderStatus status = ServiceProviderStatus.Pending)
    {
        if (string.IsNullOrWhiteSpace(nameAr) || string.IsNullOrWhiteSpace(nameEn)
            || string.IsNullOrWhiteSpace(contactEmail) || string.IsNullOrWhiteSpace(contactPhone))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (type == ServiceProviderType.Company && companyId is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var coverage = string.IsNullOrWhiteSpace(coverageGovernorates) ? "[]" : coverageGovernorates.Trim();

        return new ServiceProvider
        {
            UserId = userId,
            NameAr = nameAr.Trim(),
            NameEn = nameEn.Trim(),
            Type = type,
            CompanyId = companyId,
            ContactEmail = contactEmail.Trim(),
            ContactPhone = contactPhone.Trim(),
            CoverageGovernorates = coverage,
            IsVerified = verified,
            Status = status,
            CreatedAt = now,
        };
    }

    public void Approve(DateTimeOffset now)
    {
        IsVerified = true;
        Status = ServiceProviderStatus.Approved;
        MarkUpdated(now);
    }

    public void SetCoverage(string coverageGovernorates, DateTimeOffset now)
    {
        CoverageGovernorates = string.IsNullOrWhiteSpace(coverageGovernorates) ? "[]" : coverageGovernorates.Trim();
        MarkUpdated(now);
    }

    public void LinkUser(Guid userId, DateTimeOffset now)
    {
        UserId = userId;
        MarkUpdated(now);
    }

    public void RecordRating(int rating, DateTimeOffset now)
    {
        var total = (RatingAverage * RatingCount) + rating;
        RatingCount += 1;
        RatingAverage = Math.Round(total / RatingCount, 2, MidpointRounding.AwayFromZero);
        MarkUpdated(now);
    }

    public bool IsEligibleForAssignment => Status == ServiceProviderStatus.Approved && IsVerified;
}

/// <summary>
/// A customer installation request. `AddressSnapshot` is frozen at creation (INV-38).
/// `OpenItemSetKey` stores the canonical sorted order-item ids; the database enforces one open
/// request per `(customer_user_id, open_item_set_key)` with a partial unique index over the open
/// statuses. It is always retained so a failed visit can be rescheduled.
/// </summary>
public sealed class InstallationRequest : AuditableEntity
{
    private InstallationRequest() { }

    public string RequestNumber { get; private set; } = string.Empty;
    public Guid? OrderId { get; private set; }
    public Guid? VendorOrderId { get; private set; }
    public Guid CustomerUserId { get; private set; }
    public Guid? ServiceProviderId { get; private set; }
    public string AddressSnapshot { get; private set; } = "{}";
    public string OrderItemIds { get; private set; } = "[]";
    public string OpenItemSetKey { get; private set; } = string.Empty;
    public string ProductSummary { get; private set; } = string.Empty;
    public string ContactName { get; private set; } = string.Empty;
    public string ContactPhone { get; private set; } = string.Empty;
    public string PreferredWindows { get; private set; } = "[]";
    public InstallationRequestStatus Status { get; private set; } = InstallationRequestStatus.Requested;
    public DateOnly? RequestedDate { get; private set; }
    public DateTimeOffset? ScheduledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public decimal? Price { get; private set; }
    public string? Currency { get; private set; }
    public string? Notes { get; private set; }
    public string? AccessNotes { get; private set; }
    public Guid? SignatureFileAssetId { get; private set; }
    public string CustomerPhotoFileIds { get; private set; } = "[]";
    public int? Rating { get; private set; }
    public string? CustomerComment { get; private set; }
    public string? FailureReason { get; private set; }

    public static InstallationRequest Create(
        string requestNumber,
        Guid orderId,
        Guid? vendorOrderId,
        Guid customerUserId,
        string addressSnapshot,
        string orderItemIds,
        string openItemSetKey,
        string productSummary,
        string preferredWindows,
        string contactName,
        string contactPhone,
        string? notes,
        string? accessNotes,
        DateOnly? requestedDate,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(requestNumber) || orderId == Guid.Empty || customerUserId == Guid.Empty
            || string.IsNullOrWhiteSpace(addressSnapshot) || string.IsNullOrWhiteSpace(openItemSetKey)
            || string.IsNullOrWhiteSpace(contactName) || string.IsNullOrWhiteSpace(contactPhone))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new InstallationRequest
        {
            RequestNumber = requestNumber,
            OrderId = orderId,
            VendorOrderId = vendorOrderId,
            CustomerUserId = customerUserId,
            AddressSnapshot = addressSnapshot,
            OrderItemIds = orderItemIds,
            OpenItemSetKey = openItemSetKey,
            ProductSummary = productSummary,
            PreferredWindows = preferredWindows,
            ContactName = contactName.Trim(),
            ContactPhone = contactPhone.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            AccessNotes = string.IsNullOrWhiteSpace(accessNotes) ? null : accessNotes.Trim(),
            RequestedDate = requestedDate,
            Status = InstallationRequestStatus.Requested,
            CreatedAt = now,
        };
    }

    public void Assign(Guid serviceProviderId, DateTimeOffset now)
    {
        if (serviceProviderId == Guid.Empty) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (Status is not (InstallationRequestStatus.Requested or InstallationRequestStatus.Assigned))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        ServiceProviderId = serviceProviderId;
        Status = InstallationRequestStatus.Assigned;
        MarkUpdated(now);
    }

    public void Schedule(DateTimeOffset scheduledAt, DateTimeOffset now)
    {
        if (Status != InstallationRequestStatus.Assigned) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = InstallationRequestStatus.Scheduled;
        ScheduledAt = scheduledAt;
        MarkUpdated(now);
    }

    public void Start(DateTimeOffset now)
    {
        if (Status != InstallationRequestStatus.Scheduled) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = InstallationRequestStatus.InProgress;
        MarkUpdated(now);
    }

    /// <summary>Provider records evidence; customer confirmation performs the final request transition.</summary>
    public void RecordCompletionEvidence(DateTimeOffset now)
    {
        if (Status != InstallationRequestStatus.InProgress) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        MarkUpdated(now);
    }

    public void ConfirmByCustomer(
        bool satisfied,
        int? rating,
        string? comment,
        Guid? signatureFileAssetId,
        string customerPhotoFileIds,
        string? failureReason,
        DateTimeOffset now)
    {
        if (Status is not (InstallationRequestStatus.InProgress or InstallationRequestStatus.Scheduled))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (rating is < 1 or > 5) throw new BusinessRuleException(ErrorCodes.ValidationError);

        Status = satisfied ? InstallationRequestStatus.Completed : InstallationRequestStatus.Failed;
        CompletedAt = now;
        Rating = rating;
        CustomerComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        SignatureFileAssetId = signatureFileAssetId;
        CustomerPhotoFileIds = string.IsNullOrWhiteSpace(customerPhotoFileIds) ? "[]" : customerPhotoFileIds;
        FailureReason = satisfied
            ? null
            : (string.IsNullOrWhiteSpace(failureReason) ? "Customer reported dissatisfaction." : failureReason.Trim());
        MarkUpdated(now);
    }

    public void FailByProvider(string reason, DateTimeOffset now)
    {
        if (Status != InstallationRequestStatus.InProgress) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessRuleException(ErrorCodes.ValidationError);
        Status = InstallationRequestStatus.Failed;
        CompletedAt = now;
        FailureReason = reason.Trim();
        MarkUpdated(now);
    }

    public void ReturnToAssignedForReschedule(DateTimeOffset now)
    {
        if (Status is InstallationRequestStatus.Completed or InstallationRequestStatus.Cancelled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (Status == InstallationRequestStatus.Requested)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = InstallationRequestStatus.Assigned;
        ScheduledAt = null;
        MarkUpdated(now);
    }
}

/// <summary>
/// One appointment row. ScheduledStart/ScheduledEnd are immutable after creation; a reschedule
/// marks the old row `Rescheduled` and inserts a new row. No method changes the time.
/// </summary>
public sealed class InstallationAppointment : AuditableEntity
{
    private InstallationAppointment() { }

    public Guid InstallationRequestId { get; private set; }
    public Guid ServiceProviderId { get; private set; }
    public DateTimeOffset ScheduledStart { get; private set; }
    public DateTimeOffset ScheduledEnd { get; private set; }
    public InstallationAppointmentStatus Status { get; private set; } = InstallationAppointmentStatus.Scheduled;
    public string? TechnicianName { get; private set; }
    public string? CompletionNotes { get; private set; }
    public Guid? EvidenceFileId { get; private set; }
    public Guid? RescheduledFromId { get; private set; }
    public string? Reason { get; private set; }

    public static InstallationAppointment Create(
        Guid installationRequestId,
        Guid serviceProviderId,
        DateTimeOffset scheduledStart,
        DateTimeOffset scheduledEnd,
        InstallationAppointmentStatus status,
        DateTimeOffset now,
        Guid? rescheduledFromId = null,
        string? technicianName = null,
        string? reason = null)
    {
        if (installationRequestId == Guid.Empty || serviceProviderId == Guid.Empty || scheduledEnd <= scheduledStart)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new InstallationAppointment
        {
            InstallationRequestId = installationRequestId,
            ServiceProviderId = serviceProviderId,
            ScheduledStart = scheduledStart,
            ScheduledEnd = scheduledEnd,
            Status = status,
            RescheduledFromId = rescheduledFromId,
            TechnicianName = technicianName,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            CreatedAt = now,
        };
    }

    public void MarkScheduled(DateTimeOffset now)
    {
        if (Status == InstallationAppointmentStatus.Scheduled) return;
        if (Status != InstallationAppointmentStatus.Requested) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = InstallationAppointmentStatus.Scheduled;
        MarkUpdated(now);
    }

    public void AssignProvider(Guid serviceProviderId, DateTimeOffset now)
    {
        if (Status is InstallationAppointmentStatus.Cancelled or InstallationAppointmentStatus.Rescheduled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        ServiceProviderId = serviceProviderId;
        MarkUpdated(now);
    }

    public void Start(DateTimeOffset now)
    {
        if (Status != InstallationAppointmentStatus.Scheduled) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = InstallationAppointmentStatus.InProgress;
        MarkUpdated(now);
    }

    public void CompleteWithEvidence(Guid evidenceFileId, string? notes, DateTimeOffset now, string? technicianName = null)
    {
        if (Status != InstallationAppointmentStatus.InProgress) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (evidenceFileId == Guid.Empty) throw new BusinessRuleException(ErrorCodes.ValidationError);
        EvidenceFileId = evidenceFileId;
        CompletionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        TechnicianName = string.IsNullOrWhiteSpace(technicianName) ? null : technicianName.Trim();
        Status = InstallationAppointmentStatus.Completed;
        MarkUpdated(now);
    }

    public void MarkFailed(string? reason, DateTimeOffset now)
    {
        if (Status is InstallationAppointmentStatus.Cancelled or InstallationAppointmentStatus.Rescheduled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = InstallationAppointmentStatus.Failed;
        if (!string.IsNullOrWhiteSpace(reason)) Reason = reason.Trim();
        MarkUpdated(now);
    }

    public void CompleteByCustomer(DateTimeOffset now)
    {
        if (Status is InstallationAppointmentStatus.Cancelled or InstallationAppointmentStatus.Rescheduled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = InstallationAppointmentStatus.Completed;
        MarkUpdated(now);
    }

    public void MarkRescheduled(string reason, DateTimeOffset now)
    {
        if (Status is InstallationAppointmentStatus.Cancelled or InstallationAppointmentStatus.Rescheduled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = InstallationAppointmentStatus.Rescheduled;
        Reason = string.IsNullOrWhiteSpace(reason) ? Reason : reason.Trim();
        MarkUpdated(now);
    }
}
