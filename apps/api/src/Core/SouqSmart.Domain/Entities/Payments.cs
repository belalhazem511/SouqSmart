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

    public void MarkPaid(DateTimeOffset now)
    {
        Status = PaymentStatus.Paid;
        PaidAt = now;
        MarkUpdated(now);
    }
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