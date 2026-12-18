using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A consultation request. No price or amount column exists: commercial policy is TBD(OD-01/OD-04).
/// `Notes` is internal-only; `VisibleNotesAr/En` are the customer-visible subset. Attachments are
/// ids of files the customer owns; only metadata is returned, never a storage key.
/// </summary>
public sealed class ConsultationRequest : AuditableEntity
{
    private ConsultationRequest() { }

    public string RequestNumber { get; private set; } = string.Empty;
    public Guid CustomerUserId { get; private set; }
    public Guid? BusinessProfileId { get; private set; }
    public ConsultationTopic Topic { get; private set; } = ConsultationTopic.Other;
    public string Description { get; private set; } = string.Empty;
    public DateOnly? PreferredDate { get; private set; }
    public DateTimeOffset? ScheduledAt { get; private set; }
    public Guid? AssignedToUserId { get; private set; }
    public ConsultationRequestStatus Status { get; private set; } = ConsultationRequestStatus.Requested;
    public string? MeetingReference { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Internal consultant notes. Never serialized into a customer response.</summary>
    public string? Notes { get; private set; }

    public ConsultationChannel Channel { get; private set; } = ConsultationChannel.Phone;
    public string ContactName { get; private set; } = string.Empty;
    public string ContactPhone { get; private set; } = string.Empty;
    public string PreferredSlots { get; private set; } = "[]";
    public string AttachmentFileIds { get; private set; } = "[]";
    public string? VisibleNotesAr { get; private set; }
    public string? VisibleNotesEn { get; private set; }
    public string? OutcomeSummaryAr { get; private set; }
    public string? OutcomeSummaryEn { get; private set; }

    public static ConsultationRequest Create(
        string requestNumber,
        Guid customerUserId,
        Guid? businessProfileId,
        ConsultationTopic topic,
        string description,
        ConsultationChannel channel,
        string contactName,
        string contactPhone,
        string? preferredSlots,
        string? attachmentFileIds,
        DateOnly? preferredDate,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(requestNumber) || customerUserId == Guid.Empty
            || string.IsNullOrWhiteSpace(description) || description.Length > 2000
            || string.IsNullOrWhiteSpace(contactName) || string.IsNullOrWhiteSpace(contactPhone))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new ConsultationRequest
        {
            RequestNumber = requestNumber,
            CustomerUserId = customerUserId,
            BusinessProfileId = businessProfileId,
            Topic = topic,
            Description = description.Trim(),
            Channel = channel,
            ContactName = contactName.Trim(),
            ContactPhone = contactPhone.Trim(),
            PreferredSlots = string.IsNullOrWhiteSpace(preferredSlots) ? "[]" : preferredSlots,
            AttachmentFileIds = string.IsNullOrWhiteSpace(attachmentFileIds) ? "[]" : attachmentFileIds,
            PreferredDate = preferredDate,
            Status = ConsultationRequestStatus.Requested,
            CreatedAt = now,
        };
    }

    /// <summary>Requested → Expired (system worker, DB clock). No-op when another state won.</summary>
    public bool Expire(DateTimeOffset now)
    {
        if (Status != ConsultationRequestStatus.Requested) return false;
        Status = ConsultationRequestStatus.Expired;
        MarkUpdated(now);
        return true;
    }

    public void Schedule(Guid consultantUserId, DateTimeOffset scheduledAt, DateTimeOffset now)
    {
        if (Status != ConsultationRequestStatus.Requested) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (consultantUserId == Guid.Empty) throw new BusinessRuleException(ErrorCodes.ValidationError);
        AssignedToUserId = consultantUserId;
        ScheduledAt = scheduledAt;
        Status = ConsultationRequestStatus.Scheduled;
        MarkUpdated(now);
    }

    public void Complete(string? outcomeSummaryAr, string? outcomeSummaryEn, DateTimeOffset now)
    {
        if (Status != ConsultationRequestStatus.Scheduled) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = ConsultationRequestStatus.Completed;
        CompletedAt = now;
        OutcomeSummaryAr = string.IsNullOrWhiteSpace(outcomeSummaryAr) ? null : outcomeSummaryAr.Trim();
        OutcomeSummaryEn = string.IsNullOrWhiteSpace(outcomeSummaryEn) ? null : outcomeSummaryEn.Trim();
        MarkUpdated(now);
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status is not (ConsultationRequestStatus.Requested or ConsultationRequestStatus.Scheduled))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = ConsultationRequestStatus.Cancelled;
        MarkUpdated(now);
    }

    public void SetInternalNotes(string? notes) => Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    public void SetVisibleNotes(string? notesAr, string? notesEn)
    {
        VisibleNotesAr = string.IsNullOrWhiteSpace(notesAr) ? null : notesAr.Trim();
        VisibleNotesEn = string.IsNullOrWhiteSpace(notesEn) ? null : notesEn.Trim();
    }
}
