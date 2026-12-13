using System.Text.Json;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Finance;

public enum WebhookVerification
{
    Valid,
    Rejected,
}

/// <summary>
/// Signature verification is provider-neutral on purpose (OD-03): HMAC-SHA256 over
/// `timestamp.body`, a configured secret, a constant-time comparison and a configured tolerance
/// window. Nothing about a real provider appears in the API.
/// </summary>
public interface IPaymentWebhookVerifier
{
    WebhookVerification Verify(string provider, string? signature, string? timestamp, string body, DateTimeOffset now);
}

public sealed record PaymentWebhookCommand(
    string Provider,
    string? Signature,
    string? Timestamp,
    string Body) : IAnonymousRequest, IRequest<WebhookResult>;

public sealed record WebhookResult(bool Received);

public sealed class PaymentWebhookValidator : AbstractValidator<PaymentWebhookCommand>
{
    public PaymentWebhookValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Body).NotEmpty();
    }
}

public sealed record PaymentWebhookEvent(
    string? EventId,
    string? Type,
    Guid? PaymentId,
    decimal? Amount,
    string? Currency,
    string? ProviderReference);

public sealed class PaymentWebhookHandler(
    IFinanceStore finance,
    IOrderStore orders,
    IPaymentWebhookVerifier verifier,
    TimeProvider clock) : IRequestHandler<PaymentWebhookCommand, WebhookResult>
{
    private static readonly HashSet<string> KnownTypes =
        new(StringComparer.Ordinal) { "payment.captured", "payment.failed", "payment.refunded" };

    public async Task<WebhookResult> Handle(PaymentWebhookCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        // Every failure answers the same way: a caller never learns which check refused it.
        if (verifier.Verify(request.Provider, request.Signature, request.Timestamp, request.Body, now)
            != WebhookVerification.Valid)
        {
            throw new BusinessRuleException(ErrorCodes.WebhookSignatureInvalid);
        }

        PaymentWebhookEvent? payload;
        try
        {
            payload = JsonSerializer.Deserialize<PaymentWebhookEvent>(
                request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            throw new BusinessRuleException(ErrorCodes.BadRequest);
        }

        if (payload is null || string.IsNullOrWhiteSpace(payload.EventId))
        {
            throw new BusinessRuleException(ErrorCodes.BadRequest);
        }

        // An unknown event is acknowledged (a 4xx makes a provider retry forever) and changes nothing.
        if (payload.Type is null || !KnownTypes.Contains(payload.Type))
        {
            return new WebhookResult(true);
        }

        var scope = "webhook." + request.Provider;
        await using var transaction = await finance.BeginTransactionAsync(cancellationToken);

        var keyHash = PaymentKeys.Hash(payload.EventId);
        await finance.AcquireIdempotencyLockAsync(scope, keyHash, cancellationToken);

        var seen = await finance.FindIdempotencyAsync(scope, keyHash, cancellationToken);
        if (seen is not null)
        {
            // Replay of the same verified event: the stored result, no second ledger row (RACE-04).
            return new WebhookResult(true);
        }

        var record = IdempotencyRecord.Create(scope, keyHash, keyHash, TimeSpan.FromHours(24), now);
        await finance.AddIdempotencyAsync(record, cancellationToken);
        await finance.SaveChangesAsync(cancellationToken);

        if (payload.PaymentId is null)
        {
            record.Complete(200, "{\"received\":true}", nameof(Payment), Guid.Empty, now);
            await finance.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WebhookResult(true);
        }

        var payment = await finance.FindPaymentAsync(payload.PaymentId.Value, cancellationToken);
        if (payment is null)
        {
            record.Complete(200, "{\"received\":true}", nameof(Payment), Guid.Empty, now);
            await finance.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WebhookResult(true);
        }

        if (payload.Amount is { } amount && amount != payment.Amount)
        {
            throw new BusinessRuleException(ErrorCodes.PaymentAmountMismatch);
        }

        if (payload.Type == "payment.failed")
        {
            await finance.TryMarkPaymentFailedAsync(payment.Id, "ProviderFailure", now, cancellationToken);
            await finance.AddAuditAsync(
                AuditLog.Record("PaymentFailedByWebhook", nameof(Payment), payment.Id.ToString(), now, null),
                cancellationToken);
            record.Complete(200, "{\"received\":true}", nameof(Payment), payment.Id, now);
            await finance.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WebhookResult(true);
        }

        if (payload.Type == "payment.refunded")
        {
            // Refunds are entity-only in S8: the event is acknowledged and recorded, never invented.
            await finance.AddAuditAsync(
                AuditLog.Record("RefundEventAcknowledged", nameof(Payment), payment.Id.ToString(), now, null),
                cancellationToken);
            record.Complete(200, "{\"received\":true}", nameof(Payment), payment.Id, now);
            await finance.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WebhookResult(true);
        }

        // A capture that lands after the order was cancelled or expired is recorded for reconciliation
        // and NOT applied (RACE-05): the money is real, the order state is not changed.
        var group = await finance.FindPaymentGroupAsync(payment.PaymentGroupId, cancellationToken);
        var order = group?.OrderId is { } orderId ? await orders.FindByIdAsync(orderId, cancellationToken) : null;
        if (order is { Status: OrderStatus.Cancelled or OrderStatus.Refunded })
        {
            await finance.AddLedgerAsync(
                FinancialTransaction.Record(
                    FinancialTransactionType.Adjustment,
                    payment.Amount,
                    payment.Currency,
                    now,
                    orderId: order.Id,
                    paymentId: payment.Id,
                    description: "LateCaptureReconciliation"),
                cancellationToken);
            await finance.AddAuditAsync(
                AuditLog.Record("LateCaptureRecorded", nameof(Payment), payment.Id.ToString(), now, null),
                cancellationToken);
            record.Complete(200, "{\"received\":true}", nameof(Payment), payment.Id, now);
            await finance.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WebhookResult(true);
        }

        await finance.BindProviderAsync(payment.Id, request.Provider, payload.EventId, cancellationToken);
        await PaymentCapture.ApplyAsync(
            finance, orders, payment, null, payload.ProviderReference, payload.EventId, now, cancellationToken);

        record.Complete(200, "{\"received\":true}", nameof(Payment), payment.Id, now);
        await finance.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new WebhookResult(true);
    }
}
