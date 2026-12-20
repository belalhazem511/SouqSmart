using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>A return request. Status changes go through <see cref="TransitionTo"/> only.</summary>
public sealed class ReturnRequest : AuditableEntity
{
    private ReturnRequest() { }

    public string ReturnNumber { get; private set; } = string.Empty;
    public Guid OrderId { get; private set; }
    public Guid? VendorOrderId { get; private set; }
    public Guid CustomerUserId { get; private set; }
    public ReturnRequestStatus Status { get; private set; } = ReturnRequestStatus.Requested;
    public ReturnReason Reason { get; private set; }
    public string? Description { get; private set; }
    public string EvidenceFileIds { get; private set; } = "[]";
    public ReturnResolution PreferredResolution { get; private set; } = ReturnResolution.Refund;
    public Guid? PickupAddressId { get; private set; }
    public decimal RefundAmount { get; private set; }
    public Guid? RefundId { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public DateTimeOffset? ReceivedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    public static ReturnRequest Create(
        string returnNumber,
        Guid orderId,
        Guid? vendorOrderId,
        Guid customerUserId,
        ReturnReason reason,
        string? description,
        string evidenceFileIds,
        ReturnResolution preferredResolution,
        Guid? pickupAddressId,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(returnNumber) || orderId == Guid.Empty || customerUserId == Guid.Empty)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new ReturnRequest
        {
            ReturnNumber = returnNumber.Trim(),
            OrderId = orderId,
            VendorOrderId = vendorOrderId,
            CustomerUserId = customerUserId,
            Reason = reason,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            EvidenceFileIds = string.IsNullOrWhiteSpace(evidenceFileIds) ? "[]" : evidenceFileIds,
            PreferredResolution = preferredResolution,
            PickupAddressId = pickupAddressId,
            RequestedAt = now,
            CreatedAt = now,
        };
    }

    /// <summary>
    /// Records the snapshot refund estimate computed from the order snapshot (INV-61). The client can never
    /// set it. It is an ESTIMATE only: it is not approved, not refundable and never moves money. A real
    /// <c>Refund</c> row exists only through the gated inspection acceptance (RefundId).
    /// </summary>
    public void RecordEstimatedRefund(decimal amount, DateTimeOffset now)
    {
        if (amount < 0m)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        RefundAmount = amount;
        MarkUpdated(now);
    }

    /// <summary>The single state transition function (status machine §8). Unknown edges are refused.</summary>
    public void TransitionTo(ReturnRequestStatus target, DateTimeOffset now, decimal? refundAmount = null)
    {
        var allowed = (Status, target) switch
        {
            (ReturnRequestStatus.Requested, ReturnRequestStatus.Approved) => true,
            (ReturnRequestStatus.Requested, ReturnRequestStatus.Rejected) => true,
            (ReturnRequestStatus.Requested, ReturnRequestStatus.Cancelled) => true,
            (ReturnRequestStatus.Approved, ReturnRequestStatus.AwaitingShipment) => true,
            (ReturnRequestStatus.Approved, ReturnRequestStatus.Cancelled) => true,
            (ReturnRequestStatus.AwaitingShipment, ReturnRequestStatus.InTransit) => true,
            (ReturnRequestStatus.InTransit, ReturnRequestStatus.Received) => true,
            (ReturnRequestStatus.Received, ReturnRequestStatus.Inspecting) => true,
            (ReturnRequestStatus.Inspecting, ReturnRequestStatus.RefundPending) => true,
            (ReturnRequestStatus.Inspecting, ReturnRequestStatus.Rejected) => true,
            (ReturnRequestStatus.RefundPending, ReturnRequestStatus.Refunded) => true,
            (ReturnRequestStatus.Refunded, ReturnRequestStatus.Closed) => true,
            _ => false,
        };

        if (!allowed) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);

        if (target == ReturnRequestStatus.RefundPending)
        {
            if (refundAmount is null or <= 0m) throw new BusinessRuleException(ErrorCodes.ValidationError);
            RefundAmount = refundAmount.Value;
        }

        Status = target;
        if (target == ReturnRequestStatus.Approved) ApprovedAt = now;
        if (target == ReturnRequestStatus.Received) ReceivedAt = now;
        if (target is ReturnRequestStatus.Refunded or ReturnRequestStatus.Closed or ReturnRequestStatus.Rejected or ReturnRequestStatus.Cancelled)
        {
            ResolvedAt = now;
        }

        MarkUpdated(now);
    }

    public bool CanCancel => Status is ReturnRequestStatus.Requested or ReturnRequestStatus.Approved;
}

public sealed class ReturnItem : AuditableEntity
{
    private ReturnItem() { }

    public Guid ReturnRequestId { get; private set; }
    public Guid OrderItemId { get; private set; }
    public int Quantity { get; private set; }
    public string? Reason { get; private set; }
    public ReturnItemCondition Condition { get; private set; } = ReturnItemCondition.Unopened;
    public decimal RefundAmount { get; private set; }

    public static ReturnItem Create(Guid returnRequestId, Guid orderItemId, int quantity, string? reason, decimal refundAmount, DateTimeOffset now)
    {
        if (returnRequestId == Guid.Empty || orderItemId == Guid.Empty || quantity <= 0 || refundAmount < 0m)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new ReturnItem
        {
            ReturnRequestId = returnRequestId,
            OrderItemId = orderItemId,
            Quantity = quantity,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            RefundAmount = refundAmount,
            CreatedAt = now,
        };
    }
}

public sealed class Warranty : AuditableEntity
{
    private Warranty() { }

    public Guid OrderItemId { get; private set; }
    public Guid CompanyId { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public int DurationMonths { get; private set; }
    public WarrantyProvider? Provider { get; private set; }
    public string? TermsAr { get; private set; }
    public string? TermsEn { get; private set; }
    public WarrantyStatus Status { get; private set; } = WarrantyStatus.Active;
    public DateTimeOffset? ClaimedAt { get; private set; }

    public static Warranty Create(
        Guid orderItemId,
        Guid companyId,
        DateOnly startDate,
        DateOnly endDate,
        int durationMonths,
        WarrantyProvider? provider,
        string? termsAr,
        string? termsEn,
        DateTimeOffset now)
    {
        if (orderItemId == Guid.Empty || companyId == Guid.Empty || endDate < startDate || durationMonths < 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new Warranty
        {
            OrderItemId = orderItemId,
            CompanyId = companyId,
            StartDate = startDate,
            EndDate = endDate,
            DurationMonths = durationMonths,
            Provider = provider,
            TermsAr = termsAr,
            TermsEn = termsEn,
            CreatedAt = now,
        };
    }
}

/// <summary>A verified purchase review. Published immediately; moderation hides, never deletes.</summary>
public sealed class Review : AuditableEntity
{
    private Review() { }

    public Guid ProductId { get; private set; }
    public Guid? ProductVariantId { get; private set; }
    public Guid? OrderItemId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Guid CustomerUserId { get; private set; }
    public int Rating { get; private set; }
    public string? Title { get; private set; }
    public string? Body { get; private set; }
    public string MediaFileIds { get; private set; } = "[]";
    public ReviewStatus Status { get; private set; } = ReviewStatus.Published;
    public string? VendorReply { get; private set; }
    public DateTimeOffset? VendorRepliedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public uint Version { get; private set; }

    public static Review Create(
        Guid productId,
        Guid? productVariantId,
        Guid orderItemId,
        Guid? companyId,
        Guid customerUserId,
        int rating,
        string? title,
        string? body,
        string mediaFileIds,
        DateTimeOffset now)
    {
        if (productId == Guid.Empty || orderItemId == Guid.Empty || customerUserId == Guid.Empty)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (rating is < 1 or > 5) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (title is { Length: > 200 }) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (body is { Length: > 4000 }) throw new BusinessRuleException(ErrorCodes.ValidationError);

        return new Review
        {
            ProductId = productId,
            ProductVariantId = productVariantId,
            OrderItemId = orderItemId,
            CompanyId = companyId,
            CustomerUserId = customerUserId,
            Rating = rating,
            Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim(),
            Body = string.IsNullOrWhiteSpace(body) ? null : body.Trim(),
            MediaFileIds = string.IsNullOrWhiteSpace(mediaFileIds) ? "[]" : mediaFileIds,
            Status = ReviewStatus.Published,
            PublishedAt = now,
            CreatedAt = now,
        };
    }

    public void Edit(int rating, string? title, string? body, string mediaFileIds, DateTimeOffset now)
    {
        if (rating is < 1 or > 5) throw new BusinessRuleException(ErrorCodes.ValidationError);
        if (title is { Length: > 200 } || body is { Length: > 4000 })
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        Rating = rating;
        Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        Body = string.IsNullOrWhiteSpace(body) ? null : body.Trim();
        MediaFileIds = string.IsNullOrWhiteSpace(mediaFileIds) ? "[]" : mediaFileIds;
        Version += 1;
        MarkUpdated(now);
    }
}

public sealed class SupportTicket : AuditableEntity
{
    private SupportTicket() { }

    public string TicketNumber { get; private set; } = string.Empty;
    public Guid CustomerUserId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Guid? OrderId { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public TicketCategory Category { get; private set; } = TicketCategory.General;
    public TicketPriority Priority { get; private set; } = TicketPriority.Normal;
    public SupportTicketStatus Status { get; private set; } = SupportTicketStatus.Open;
    public Guid? AssignedToUserId { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public DateTimeOffset? LastMessageAt { get; private set; }

    public static SupportTicket Create(
        string ticketNumber,
        Guid customerUserId,
        Guid? companyId,
        Guid? orderId,
        string subject,
        TicketCategory category,
        TicketPriority priority,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(ticketNumber) || customerUserId == Guid.Empty)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (string.IsNullOrWhiteSpace(subject) || subject.Trim().Length > 200)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new SupportTicket
        {
            TicketNumber = ticketNumber.Trim(),
            CustomerUserId = customerUserId,
            CompanyId = companyId,
            OrderId = orderId,
            Subject = subject.Trim(),
            Category = category,
            Priority = priority,
            Status = SupportTicketStatus.Open,
            LastMessageAt = now,
            CreatedAt = now,
        };
    }

    public void ApplyReply(bool fromCustomer, bool isInternal, DateTimeOffset now)
    {
        if (isInternal) return;
        if (Status == SupportTicketStatus.Closed)
        {
            throw new BusinessRuleException(ErrorCodes.MessageTicketClosed);
        }

        if (fromCustomer)
        {
            if (Status is SupportTicketStatus.WaitingCustomer or SupportTicketStatus.Open
                or SupportTicketStatus.Reopened or SupportTicketStatus.Resolved)
            {
                Status = SupportTicketStatus.InProgress;
            }
        }
        else if (Status is SupportTicketStatus.Open or SupportTicketStatus.Reopened or SupportTicketStatus.InProgress)
        {
            Status = SupportTicketStatus.WaitingCustomer;
        }

        LastMessageAt = now;
        MarkUpdated(now);
    }

    public void Assign(Guid staffUserId, DateTimeOffset now)
    {
        if (Status == SupportTicketStatus.Closed) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        AssignedToUserId = staffUserId;
        if (Status is SupportTicketStatus.Open or SupportTicketStatus.Reopened)
        {
            Status = SupportTicketStatus.InProgress;
        }

        MarkUpdated(now);
    }
}

/// <summary>
/// A support, order or quotation conversation. Unread counters live on the conversation row and
/// are updated under its row lock in the same transaction as the message (INV-65).
/// </summary>
public sealed class Conversation : AuditableEntity
{
    private Conversation() { }

    public ConversationType Type { get; private set; } = ConversationType.Support;
    public Guid? SupportTicketId { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? QuotationRequestId { get; private set; }
    public Guid CustomerUserId { get; private set; }
    public Guid? CounterpartyCompanyId { get; private set; }
    public Guid? CounterpartyUserId { get; private set; }
    public string? Subject { get; private set; }
    public ConversationStatus Status { get; private set; } = ConversationStatus.Active;
    public DateTimeOffset? LastMessageAt { get; private set; }
    public string? LastMessagePreview { get; private set; }
    public int CustomerUnreadCount { get; private set; }
    public int CounterpartyUnreadCount { get; private set; }
    public int StaffUnreadCount { get; private set; }
    public uint Version { get; private set; }

    public static Conversation Create(
        ConversationType type,
        Guid? supportTicketId,
        Guid? orderId,
        Guid? quotationRequestId,
        Guid customerUserId,
        Guid? counterpartyCompanyId,
        Guid? counterpartyUserId,
        string? subject,
        DateTimeOffset now)
    {
        if (customerUserId == Guid.Empty) throw new BusinessRuleException(ErrorCodes.ValidationError);

        return new Conversation
        {
            Type = type,
            SupportTicketId = supportTicketId,
            OrderId = orderId,
            QuotationRequestId = quotationRequestId,
            CustomerUserId = customerUserId,
            CounterpartyCompanyId = counterpartyCompanyId,
            CounterpartyUserId = counterpartyUserId,
            Subject = string.IsNullOrWhiteSpace(subject) ? null : subject.Trim(),
            Status = ConversationStatus.Active,
            CreatedAt = now,
        };
    }

    public void AcceptMessage(Guid senderUserId, bool fromCustomer, bool fromStaff, bool isInternal, string body, DateTimeOffset now)
    {
        if (Status == ConversationStatus.Closed) throw new BusinessRuleException(ErrorCodes.MessageTicketClosed);
        LastMessageAt = now;
        if (!isInternal)
        {
            LastMessagePreview = body.Length <= 200 ? body : body[..200];
        }

        if (isInternal)
        {
            StaffUnreadCount += 1;
            Version += 1;
            MarkUpdated(now);
            return;
        }

        if (fromCustomer)
        {
            // Staff handle support tickets; the counterparty handles order/quotation threads.
            if (Type == ConversationType.Support) StaffUnreadCount += 1;
            else CounterpartyUnreadCount += 1;
        }
        else if (fromStaff)
        {
            if (Type == ConversationType.Support && IsCustomerSide(senderUserId))
            {
                CounterpartyUnreadCount += 1;
            }
            else
            {
                CustomerUnreadCount += 1;
            }
        }
        else
        {
            CustomerUnreadCount += 1;
        }

        Version += 1;
        MarkUpdated(now);
    }

    public bool IsCustomerSide(Guid userId) => userId == CustomerUserId;

    public bool IsCounterparty(Guid userId) => CounterpartyUserId == userId;

    /// <summary>Clears only the caller's own unread counter. Called under the conversation row lock.</summary>
    public void MarkRead(Guid viewerUserId, bool staffSide, DateTimeOffset now)
    {
        if (viewerUserId == CustomerUserId) CustomerUnreadCount = 0;
        else if (staffSide) StaffUnreadCount = 0;
        else CounterpartyUnreadCount = 0;
        Version += 1;
        MarkUpdated(now);
    }
}

public sealed class Message : AuditableEntity
{
    private Message() { }

    public Guid ConversationId { get; private set; }
    public Guid SenderUserId { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public string AttachmentFileIds { get; private set; } = "[]";
    public bool IsInternal { get; private set; }
    public string? ClientKey { get; private set; }
    public string? RequestHash { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    /// <summary>
    /// Text safety: up to 5000 characters (Unicode code points, not bytes, so Arabic text is not
    /// cut short), no HTML tags, no control characters other than newline, carriage return and tab,
    /// no bidirectional override or isolate characters. Arabic joiners U+200C and U+200D are kept.
    /// </summary>
    public static string NormalizeBody(string? body)
    {
        var text = (body ?? string.Empty).Trim();
        if (text.Length == 0) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var count = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            count += 1;
            if (count > 5000) throw new BusinessRuleException(ErrorCodes.ValidationError);
            var value = rune.Value;
            if (value is 0x202A or 0x202B or 0x202C or 0x202D or 0x202E or 0x2066 or 0x2067 or 0x2068 or 0x2069)
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Control && value is not ('\n' or '\r' or '\t'))
                throw new BusinessRuleException(ErrorCodes.ValidationError);
        }
        if (text.Contains('<') && text.Contains('>')) throw new BusinessRuleException(ErrorCodes.ValidationError);
        return text;
    }

    public static string ComputeRequestHash(string body, bool isInternal) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{body}\n{(isInternal ? "1" : "0")}"))).ToLowerInvariant();

    public static Message Create(
        Guid conversationId,
        Guid senderUserId,
        string body,
        string attachmentFileIds,
        bool isInternal,
        string? clientKey,
        string? requestHash,
        DateTimeOffset now)
    {
        if (conversationId == Guid.Empty || senderUserId == Guid.Empty) throw new BusinessRuleException(ErrorCodes.ValidationError);
        var text = NormalizeBody(body);

        return new Message
        {
            ConversationId = conversationId,
            SenderUserId = senderUserId,
            Body = text,
            AttachmentFileIds = string.IsNullOrWhiteSpace(attachmentFileIds) ? "[]" : attachmentFileIds,
            IsInternal = isInternal,
            ClientKey = string.IsNullOrWhiteSpace(clientKey) ? null : clientKey.Trim(),
            RequestHash = string.IsNullOrWhiteSpace(requestHash) ? null : requestHash,
            CreatedAt = now,
        };
    }
}
