using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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

namespace SouqSmart.Application.Features.Finance;

public sealed record MoneyDto(decimal Amount, string Currency);

public sealed record PaymentAttemptDto(
    Guid PaymentId,
    Guid PaymentGroupId,
    Guid OrderId,
    string Status,
    string Method,
    MoneyDto Amount,
    DateTimeOffset? ExpiresAt,
    string? Instructions);

public sealed record PaymentDto(
    Guid Id,
    Guid PaymentGroupId,
    Guid? OrderId,
    string Status,
    string? Method,
    MoneyDto Amount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt,
    string? ProviderReference,
    decimal RefundedTotal,
    decimal RefundableRemaining,
    string? TransferReference,
    DateTimeOffset? TransferSubmittedAt,
    Guid? ReceivedById);

public sealed record TransferProofDto(
    Guid PaymentId,
    string Status,
    string TransferReference,
    DateOnly TransferDate,
    MoneyDto DeclaredAmount,
    string? SenderBankName,
    DateTimeOffset SubmittedAt,
    Guid? ProofFileId);

internal static class PaymentKeys
{
    public const string InitiateScope = "payments.initiate";
    public const string RetryScope = "payments.retry";
    public const string ProofScope = "payments.transfer-proof";
    public const string ConfirmScope = "payments.confirm";

    public static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    public static string RequestHash(object request) =>
        Hash(JsonSerializer.Serialize(request));

    /// <summary>
    /// The one idempotency pattern of S8: an advisory lock per key, a stored request hash, and a replay
    /// that returns the stored body. A reused key with another payload is refused (RACE-03 family).
    /// </summary>
    public static async Task<T?> ReplayAsync<T>(
        IFinanceStore store,
        string scope,
        string key,
        string requestHash,
        CancellationToken cancellationToken)
    {
        var keyHash = Hash(key);
        await store.AcquireIdempotencyLockAsync(scope, keyHash, cancellationToken);

        var existing = await store.FindIdempotencyAsync(scope, keyHash, cancellationToken);
        if (existing is null) return default;

        if (existing.RequestHash != requestHash) throw new BusinessRuleException(ErrorCodes.IdempotencyKeyReused);
        if (existing.Status == IdempotencyStatus.Completed && existing.ResponseBody is not null)
        {
            return JsonSerializer.Deserialize<T>(existing.ResponseBody);
        }

        throw new BusinessRuleException(ErrorCodes.IdempotencyInProgress);
    }

    public static async Task<IdempotencyRecord> BeginAsync(
        IFinanceStore store,
        string scope,
        string key,
        string requestHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var record = IdempotencyRecord.Create(scope, Hash(key), requestHash, TimeSpan.FromHours(24), now);
        await store.AddIdempotencyAsync(record, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        return record;
    }
}

public sealed record InitiatePaymentCommand(
    Guid OrderId,
    Guid? PaymentGroupId,
    string Method,
    decimal? ExpectedAmount,
    string IdempotencyKey) : IRequirePermission, IRequest<PaymentAttemptDto>
{
    public string Permission => Permissions.PaymentWrite;
}

public sealed class InitiatePaymentValidator : AbstractValidator<InitiatePaymentCommand>
{
    public InitiatePaymentValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Method).Must(m => new[] { "Card", "Wallet", "BankTransfer", "Cod" }.Contains(m));
        RuleFor(x => x.IdempotencyKey).NotEmpty();
    }
}

public sealed class InitiatePaymentHandler(
    IFinanceStore finance,
    IOrderStore orders,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<InitiatePaymentCommand, PaymentAttemptDto>
{
    public async Task<PaymentAttemptDto> Handle(InitiatePaymentCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var now = clock.GetUtcNow();

        // OD-03 is open: only the two methods the platform can actually take are available.
        var method = Enum.Parse<PaymentMethod>(request.Method, true);
        if (method is not (PaymentMethod.Cod or PaymentMethod.BankTransfer))
        {
            throw new BusinessRuleException(ErrorCodes.PaymentMethodUnavailable);
        }

        var requestHash = PaymentKeys.RequestHash(request);
        await using var transaction = await finance.BeginTransactionAsync(cancellationToken);

        var replayed = await PaymentKeys.ReplayAsync<PaymentAttemptDto>(
            finance, PaymentKeys.InitiateScope, request.IdempotencyKey, requestHash, cancellationToken);
        if (replayed is not null) return replayed;

        var order = await orders.FindOwnedAsync(caller.UserId, request.OrderId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        if (order.Status != OrderStatus.PendingPayment)
        {
            throw new BusinessRuleException(
                order.Status == OrderStatus.Paid ? ErrorCodes.OrderAlreadyPaid : ErrorCodes.IllegalStateTransition);
        }

        var group = request.PaymentGroupId is { } groupId
            ? await finance.FindPaymentGroupAsync(groupId, cancellationToken)
            : await finance.FindPaymentGroupForOrderAsync(order.Id, cancellationToken);

        if (group is null || group.OrderId != order.Id) throw new NotFoundException(ErrorCodes.NotFound);
        if (group.Status is PaymentGroupStatus.Paid or PaymentGroupStatus.Cancelled or PaymentGroupStatus.Expired)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (request.ExpectedAmount is { } expected && expected != group.TotalAmount)
        {
            throw new BusinessRuleException(ErrorCodes.PaymentAmountMismatch);
        }

        var record = await PaymentKeys.BeginAsync(
            finance, PaymentKeys.InitiateScope, request.IdempotencyKey, requestHash, now, cancellationToken);

        // One open attempt per method: a second initiate returns the pending row, never a second charge.
        var open = (await finance.ListPaymentsForGroupAsync(group.Id, cancellationToken))
            .FirstOrDefault(payment => payment.Method == method
                                       && payment.Status is PaymentStatus.Pending or PaymentStatus.Authorized);

        var payment = open ?? Payment.Create(group.Id, method, group.TotalAmount, group.Currency, now);
        if (open is null)
        {
            payment.AttachIdempotency(record.Id);
            await finance.AddPaymentAsync(payment, cancellationToken);
        }

        await finance.SaveChangesAsync(cancellationToken);

        var response = new PaymentAttemptDto(
            payment.Id,
            group.Id,
            order.Id,
            payment.Status.ToString(),
            payment.Method.ToString(),
            new MoneyDto(payment.Amount, payment.Currency),
            now.AddMinutes(15),
            payment.Method == PaymentMethod.BankTransfer ? "TRANSFER_INSTRUCTIONS_PENDING" : null);

        record.Complete(201, JsonSerializer.Serialize(response), nameof(Payment), payment.Id, now);
        await finance.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return response;
    }
}

public sealed record GetPaymentQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<PaymentDto>;

public sealed class GetPaymentHandler(
    IFinanceStore finance,
    IOrderStore orders,
    ICallerContextAccessor callers) : IRequestHandler<GetPaymentQuery, PaymentDto>
{
    public async Task<PaymentDto> Handle(GetPaymentQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();

        Payment? payment = null;
        var hideMethod = false;

        // The views are tried in order of the narrowest row: an admin sees every row, the paying
        // customer sees its own, and a vendor sees the rows of the orders of its active company only.
        // A vendor caller also holds the customer permission, so the company view must be a fallback,
        // not an else branch of it.
        if (caller.Has(Permissions.AdminFinanceRead))
        {
            payment = await finance.FindPaymentAsync(request.Id, cancellationToken);
        }

        if (payment is null && caller.Has(Permissions.PaymentRead))
        {
            payment = await finance.FindOwnedPaymentAsync(caller.UserId, request.Id, cancellationToken);
        }

        if (payment is null && caller.Has(Permissions.VendorFinanceRead) && caller.ActiveCompanyId is { } companyId)
        {
            payment = await finance.FindPaymentOfCompanyAsync(companyId, request.Id, cancellationToken);
            hideMethod = true;
        }

        if (payment is null) throw new NotFoundException(ErrorCodes.NotFound);

        var group = await finance.FindPaymentGroupAsync(payment.PaymentGroupId, cancellationToken);
        var order = group?.OrderId is { } orderId ? await orders.FindByIdAsync(orderId, cancellationToken) : null;
        var refunded = await finance.SumRefundedAsync(payment.Id, cancellationToken);

        return new PaymentDto(
            payment.Id,
            payment.PaymentGroupId,
            order?.Id,
            payment.Status.ToString(),
            hideMethod ? null : payment.Method.ToString(),
            new MoneyDto(payment.Amount, payment.Currency),
            payment.CreatedAt,
            payment.PaidAt,
            payment.ProviderReference,
            refunded,
            Math.Max(0m, payment.Amount - refunded),
            payment.TransferReference,
            payment.TransferSubmittedAt,
            payment.ReceivedById);
    }
}

public sealed record RetryPaymentCommand(Guid Id, string? Method, string IdempotencyKey)
    : IRequirePermission, IRequest<PaymentAttemptDto>
{
    public string Permission => Permissions.PaymentWrite;
}

public sealed class RetryPaymentValidator : AbstractValidator<RetryPaymentCommand>
{
    public RetryPaymentValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Method).Must(m => m is null || new[] { "Card", "Wallet", "BankTransfer", "Cod" }.Contains(m));
        RuleFor(x => x.IdempotencyKey).NotEmpty();
    }
}

public sealed class RetryPaymentHandler(
    IFinanceStore finance,
    IOrderStore orders,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<RetryPaymentCommand, PaymentAttemptDto>
{
    public async Task<PaymentAttemptDto> Handle(RetryPaymentCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var now = clock.GetUtcNow();
        var requestHash = PaymentKeys.RequestHash(request);

        await using var transaction = await finance.BeginTransactionAsync(cancellationToken);

        var replayed = await PaymentKeys.ReplayAsync<PaymentAttemptDto>(
            finance, PaymentKeys.RetryScope, request.IdempotencyKey, requestHash, cancellationToken);
        if (replayed is not null) return replayed;

        var payment = await finance.FindOwnedPaymentAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        // INV-41: only a failed or expired attempt is retryable; a captured one never is.
        if (payment.Status is not (PaymentStatus.Failed or PaymentStatus.Expired))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var group = await finance.FindPaymentGroupAsync(payment.PaymentGroupId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var order = group.OrderId is { } orderId ? await orders.FindByIdAsync(orderId, cancellationToken) : null;
        if (order is null) throw new NotFoundException(ErrorCodes.NotFound);
        if (order.Status != OrderStatus.PendingPayment)
        {
            throw new BusinessRuleException(
                order.Status == OrderStatus.Paid ? ErrorCodes.OrderAlreadyPaid : ErrorCodes.IllegalStateTransition);
        }

        PaymentMethod method;
        if (request.Method is null)
        {
            method = payment.Method;
        }
        else if (!Enum.TryParse<PaymentMethod>(request.Method, true, out method)
                 || int.TryParse(request.Method, out _)
                 || !Enum.IsDefined(method))
        {
            // An unknown method string is a 400 validation error, never a 500 (S11 part 5).
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (method is not (PaymentMethod.Cod or PaymentMethod.BankTransfer))
        {
            throw new BusinessRuleException(ErrorCodes.PaymentMethodUnavailable);
        }

        var record = await PaymentKeys.BeginAsync(
            finance, PaymentKeys.RetryScope, request.IdempotencyKey, requestHash, now, cancellationToken);

        var attempt = Payment.Create(group.Id, method, payment.Amount, payment.Currency, now);
        attempt.AttachIdempotency(record.Id);
        await finance.AddPaymentAsync(attempt, cancellationToken);
        await finance.SaveChangesAsync(cancellationToken);

        var response = new PaymentAttemptDto(
            attempt.Id,
            group.Id,
            order.Id,
            attempt.Status.ToString(),
            attempt.Method.ToString(),
            new MoneyDto(attempt.Amount, attempt.Currency),
            now.AddMinutes(15),
            attempt.Method == PaymentMethod.BankTransfer ? "TRANSFER_INSTRUCTIONS_PENDING" : null);

        record.Complete(201, JsonSerializer.Serialize(response), nameof(Payment), attempt.Id, now);
        await finance.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return response;
    }
}

public sealed record SubmitTransferProofCommand(
    Guid Id,
    Guid? FileAssetId,
    string TransferReference,
    DateOnly TransferDate,
    decimal DeclaredAmount,
    string? SenderBankName,
    string IdempotencyKey) : IRequirePermission, IRequest<TransferProofDto>
{
    public string Permission => Permissions.PaymentWrite;
}

public sealed class SubmitTransferProofValidator : AbstractValidator<SubmitTransferProofCommand>
{
    public SubmitTransferProofValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TransferReference).NotEmpty().MaximumLength(120);
        RuleFor(x => x.DeclaredAmount).GreaterThan(0m);
        RuleFor(x => x.SenderBankName).MaximumLength(120);
        RuleFor(x => x.IdempotencyKey).NotEmpty();
    }
}

public sealed class SubmitTransferProofHandler(
    IFinanceStore finance,
    ICallerContextAccessor callers,
    IFileAssetStore files,
    TimeProvider clock) : IRequestHandler<SubmitTransferProofCommand, TransferProofDto>
{
    public async Task<TransferProofDto> Handle(SubmitTransferProofCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var now = clock.GetUtcNow();
        var requestHash = PaymentKeys.RequestHash(request);

        await using var transaction = await finance.BeginTransactionAsync(cancellationToken);

        var replayed = await PaymentKeys.ReplayAsync<TransferProofDto>(
            finance, PaymentKeys.ProofScope, request.IdempotencyKey, requestHash, cancellationToken);
        if (replayed is not null) return replayed;

        var payment = await finance.FindOwnedPaymentAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        // A proof file is optional until OD-25 picks storage; when one is named it must be the caller's.
        if (request.FileAssetId is { } fileId)
        {
            _ = await files.FindOwnedAsync(fileId, caller.UserId, cancellationToken)
                ?? throw new NotFoundException(ErrorCodes.NotFound);
        }

        payment.SubmitTransferProof(
            request.TransferReference,
            request.TransferDate,
            request.DeclaredAmount,
            request.SenderBankName,
            request.FileAssetId,
            now);

        var record = await PaymentKeys.BeginAsync(
            finance, PaymentKeys.ProofScope, request.IdempotencyKey, requestHash, now, cancellationToken);
        _ = record;

        await finance.AddAuditAsync(
            AuditLog.Record("TransferProofSubmitted", nameof(Payment), payment.Id.ToString(), now, caller.UserId),
            cancellationToken);

        await finance.SaveChangesAsync(cancellationToken);

        var response = new TransferProofDto(
            payment.Id,
            payment.Status.ToString(),
            payment.TransferReference!,
            payment.TransferDate!.Value,
            new MoneyDto(payment.Amount, payment.Currency),
            payment.TransferSenderBank,
            payment.TransferSubmittedAt!.Value,
            payment.ProofFileId);

        record.Complete(202, JsonSerializer.Serialize(response), nameof(Payment), payment.Id, now);
        await finance.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return response;
    }
}
