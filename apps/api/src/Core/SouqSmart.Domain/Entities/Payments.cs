using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

public sealed class PaymentGroup : AuditableEntity
{
    private PaymentGroup() { }

    public string GroupNumber { get; private set; } = string.Empty;
    public Guid? OrderId { get; private set; }
    public string Purpose { get; private set; } = "Order";
    public PaymentGroupStatus Status { get; private set; } = PaymentGroupStatus.Pending;
    public string? Provider { get; private set; }
    public decimal TotalAmount { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public uint Version { get; private set; }

    public static PaymentGroup Create(
        string groupNumber,
        Guid? orderId,
        decimal totalAmount,
        string currency,
        DateTimeOffset now) =>
        new()
        {
            GroupNumber = groupNumber,
            OrderId = orderId,
            TotalAmount = totalAmount,
            Currency = currency,
            CreatedAt = now,
        };

    public void SetStatus(PaymentGroupStatus status, DateTimeOffset now)
    {
        Status = status;
        MarkUpdated(now);
    }

    /// <summary>The group reaches `Paid` only through a verified capture or an explicit confirmation.</summary>
    public void MarkPaid(DateTimeOffset now)
    {
        if (Status is not (PaymentGroupStatus.Pending or PaymentGroupStatus.Processing))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = PaymentGroupStatus.Paid;
        MarkUpdated(now);
    }

    public void MarkFailed(DateTimeOffset now)
    {
        if (Status is not (PaymentGroupStatus.Pending or PaymentGroupStatus.Processing))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = PaymentGroupStatus.Failed;
        MarkUpdated(now);
    }

    public void MarkCancelled(DateTimeOffset now)
    {
        if (Status is PaymentGroupStatus.Paid or PaymentGroupStatus.Cancelled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = PaymentGroupStatus.Cancelled;
        MarkUpdated(now);
    }

    public void MarkExpired(DateTimeOffset now)
    {
        if (Status is PaymentGroupStatus.Paid or PaymentGroupStatus.Expired or PaymentGroupStatus.Cancelled)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = PaymentGroupStatus.Expired;
        MarkUpdated(now);
    }
}

public sealed class Payment : AuditableEntity
{
    private Payment() { }

    public Guid PaymentGroupId { get; private set; }
    public PaymentMethod Method { get; private set; }
    public string? Provider { get; private set; }
    public string? ProviderReference { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.Pending;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public DateTimeOffset? PaidAt { get; private set; }
    public string? FailedReason { get; private set; }
    public Guid? ReceivedById { get; private set; }
    public Guid? ProofFileId { get; private set; }
    public Guid? IdempotencyRecordId { get; private set; }
    public string? ProviderEventId { get; private set; }

    // Bank-transfer proof (OD-25: no storage vendor, so the reference is the record).
    public string? TransferReference { get; private set; }
    public decimal? TransferDeclaredAmount { get; private set; }
    public DateOnly? TransferDate { get; private set; }
    public string? TransferSenderBank { get; private set; }
    public DateTimeOffset? TransferSubmittedAt { get; private set; }
    public uint Version { get; private set; }

    public static Payment Create(
        Guid paymentGroupId,
        PaymentMethod method,
        decimal amount,
        string currency,
        DateTimeOffset now) =>
        new()
        {
            PaymentGroupId = paymentGroupId,
            Method = method,
            Amount = amount,
            Currency = currency,
            CreatedAt = now,
        };

    public bool IsCapturable => Status is PaymentStatus.Pending or PaymentStatus.Authorized;

    /// <summary>Binds the payment to the provider that reported it; the pair is unique (INV-42).</summary>
    public void AttachProvider(string provider)
    {
        if (Provider is not null && Provider != provider)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Provider = provider;
    }

    public void MarkAuthorized(DateTimeOffset now)
    {
        if (Status != PaymentStatus.Pending) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = PaymentStatus.Authorized;
        MarkUpdated(now);
    }

    /// <summary>
    /// Capture. INV-41: only a verified provider response or an explicit manual confirmation reaches here,
    /// and the caller has already compared the amount.
    /// </summary>
    public void MarkPaid(DateTimeOffset now, Guid? receivedBy = null, string? providerReference = null)
    {
        if (!IsCapturable) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (providerReference is not null && ProviderReference is not null && ProviderReference != providerReference)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = PaymentStatus.Paid;
        PaidAt = now;
        ProviderReference ??= providerReference;
        ReceivedById ??= receivedBy;
        MarkUpdated(now);
    }

    public void MarkFailed(string? reason, DateTimeOffset now)
    {
        if (!IsCapturable) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = PaymentStatus.Failed;
        FailedReason = reason;
        MarkUpdated(now);
    }

    public void MarkExpired(DateTimeOffset now)
    {
        if (!IsCapturable) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = PaymentStatus.Expired;
        MarkUpdated(now);
    }

    public void MarkCancelled(DateTimeOffset now)
    {
        if (!IsCapturable) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = PaymentStatus.Cancelled;
        MarkUpdated(now);
    }

    /// <summary>Refund totals decide between partial and full (INV-44 keeps the sum under the capture).</summary>
    public void ApplyRefunded(decimal refundedTotal, DateTimeOffset now)
    {
        if (Status is not (PaymentStatus.Paid or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (refundedTotal < 0m || refundedTotal > Amount)
        {
            throw new BusinessRuleException(ErrorCodes.RefundExceedsCaptured);
        }

        Status = refundedTotal >= Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        MarkUpdated(now);
    }

    /// <summary>
    /// Bank-transfer proof. The payment stays `Pending`; only an admin confirmation captures it.
    /// A second proof supersedes the first (both rows are kept in the audit trail).
    /// </summary>
    public void SubmitTransferProof(
        string transferReference,
        DateOnly transferDate,
        decimal declaredAmount,
        string? senderBank,
        Guid? proofFileId,
        DateTimeOffset now)
    {
        if (Method != PaymentMethod.BankTransfer) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (Status != PaymentStatus.Pending) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (declaredAmount != Amount) throw new BusinessRuleException(ErrorCodes.PaymentAmountMismatch);
        if (string.IsNullOrWhiteSpace(transferReference)) throw new BusinessRuleException(ErrorCodes.ValidationError);

        TransferReference = transferReference.Trim();
        TransferDate = transferDate;
        TransferDeclaredAmount = declaredAmount;
        TransferSenderBank = senderBank;
        ProofFileId = proofFileId ?? ProofFileId;
        TransferSubmittedAt = now;
        MarkUpdated(now);
    }

    public void AttachIdempotency(Guid recordId) => IdempotencyRecordId = recordId;

    public void AttachProviderEvent(string eventId) => ProviderEventId = eventId;
}

public sealed class IdempotencyRecord : AuditableEntity
{
    private IdempotencyRecord() { }

    public string Scope { get; private set; } = string.Empty;
    public string KeyHash { get; private set; } = string.Empty;
    public string RequestHash { get; private set; } = string.Empty;
    public IdempotencyStatus Status { get; private set; } = IdempotencyStatus.InProgress;
    public int? ResponseStatusCode { get; private set; }
    public string? ResponseBody { get; private set; }
    public string? ResourceType { get; private set; }
    public Guid? ResourceId { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    public static IdempotencyRecord Create(
        string scope,
        string keyHash,
        string requestHash,
        TimeSpan retention,
        DateTimeOffset now) =>
        new()
        {
            Scope = scope,
            KeyHash = keyHash,
            RequestHash = requestHash,
            ExpiresAt = now.Add(retention),
            CreatedAt = now,
        };

    public void Complete(int statusCode, string responseBody, string resourceType, Guid resourceId, DateTimeOffset now)
    {
        Status = IdempotencyStatus.Completed;
        ResponseStatusCode = statusCode;
        ResponseBody = responseBody;
        ResourceType = resourceType;
        ResourceId = resourceId;
        MarkUpdated(now);
    }

    public void Fail(DateTimeOffset now)
    {
        Status = IdempotencyStatus.Failed;
        MarkUpdated(now);
    }
}