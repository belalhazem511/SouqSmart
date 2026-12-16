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

public sealed record InvoiceDto(
    Guid Id,
    string InvoiceNumber,
    DateTimeOffset? IssuedAt,
    string Status,
    MoneyDto Total,
    MoneyDto TaxTotal,
    string? PdfUrl,
    string? VoidReason);

public sealed record SettlementDto(
    Guid Id,
    Guid CompanyId,
    DateOnly PeriodFrom,
    DateOnly PeriodTo,
    string Status,
    decimal GrossSales,
    decimal CommissionTotal,
    decimal RefundTotal,
    decimal AdjustmentTotal,
    decimal NetPayable,
    string Currency,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? PaidAt,
    string? PaymentReference);

public sealed record FinancialTransactionDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string Type,
    decimal Amount,
    string Currency,
    string Sign,
    Guid? OrderId,
    Guid? VendorOrderId,
    Guid? SettlementId,
    Guid? RefundId,
    string? Description,
    decimal? RunningBalance);

public sealed record PaymentAdminDto(
    Guid Id,
    Guid PaymentGroupId,
    Guid? OrderId,
    string? OrderNumber,
    string Status,
    string Method,
    MoneyDto Amount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt,
    string? ProviderReference,
    string? TransferReference,
    Guid? ReceivedById);

/// <summary>`POST /admin/payments/:id/confirm`. The manual confirmation of a bank transfer (PA-39).</summary>
public sealed record ConfirmTransferCommand(Guid Id) : IRequirePermission, IRequest<PaymentDto>
{
    public string Permission => Permissions.AdminFinanceWrite;
}

public sealed class ConfirmTransferHandler(
    IFinanceStore finance,
    IOrderStore orders,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<ConfirmTransferCommand, PaymentDto>
{
    public async Task<PaymentDto> Handle(ConfirmTransferCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var now = clock.GetUtcNow();

        await using var transaction = await finance.BeginTransactionAsync(cancellationToken);

        var payment = await finance.FindPaymentAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        // INV-41: only a pending bank transfer with a submitted reference can be confirmed by hand.
        if (payment.Method != PaymentMethod.BankTransfer || !payment.IsCapturable)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        if (string.IsNullOrWhiteSpace(payment.TransferReference))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var reference = "TRANSFER:" + payment.TransferReference;
        var capturedNow = await PaymentCapture.ApplyAsync(
            finance, orders, payment, caller.UserId, reference, null, now, cancellationToken);
        if (!capturedNow)
        {
            // A parallel confirmation or webhook captured the payment first: the same answer as
            // repeating the call after it is already Paid, and no second audit row.
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        await finance.AddAuditAsync(
            AuditLog.Record(
                "TransferConfirmed",
                nameof(Payment),
                payment.Id.ToString(),
                now,
                caller.UserId,
                "admin.finance.write"),
            cancellationToken);

        await finance.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var captured = await finance.FindPaymentSnapshotAsync(payment.Id, cancellationToken) ?? payment;
        var refunded = await finance.SumRefundedAsync(payment.Id, cancellationToken);
        var group = await finance.FindPaymentGroupAsync(payment.PaymentGroupId, cancellationToken);
        var order = group?.OrderId is { } orderId ? await orders.FindByIdAsync(orderId, cancellationToken) : null;

        return new PaymentDto(
            captured.Id,
            captured.PaymentGroupId,
            order?.Id,
            captured.Status.ToString(),
            captured.Method.ToString(),
            new MoneyDto(captured.Amount, captured.Currency),
            captured.CreatedAt,
            captured.PaidAt,
            captured.ProviderReference,
            refunded,
            Math.Max(0m, captured.Amount - refunded),
            captured.TransferReference,
            captured.TransferSubmittedAt,
            captured.ReceivedById);
    }
}

public sealed record GetOrderInvoicesQuery(Guid OrderId, int PageIndex, int PageSize)
    : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<InvoiceDto>>;

public sealed class GetOrderInvoicesValidator : AbstractValidator<GetOrderInvoicesQuery>
{
    public GetOrderInvoicesValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
    }
}

public sealed class GetOrderInvoicesHandler(
    IFinanceStore finance,
    IOrderStore orders,
    ICallerContextAccessor callers) : IRequestHandler<GetOrderInvoicesQuery, PaginatedResponse<InvoiceDto>>
{
    public async Task<PaginatedResponse<InvoiceDto>> Handle(GetOrderInvoicesQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();

        var order = caller.Has(Permissions.AdminFinanceRead)
            ? await orders.FindByIdAsync(request.OrderId, cancellationToken)
            : await orders.FindOwnedAsync(caller.UserId, request.OrderId, cancellationToken);

        if (order is null) throw new NotFoundException(ErrorCodes.NotFound);

        var (items, total) = await finance.ListInvoicesAsync(
            order.Id, request.PageIndex, request.PageSize, cancellationToken);

        var data = items
            .Select(invoice => new InvoiceDto(
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.IssuedAt,
                invoice.Status.ToString(),
                new MoneyDto(invoice.Total, invoice.Currency),
                new MoneyDto(invoice.TaxTotal, invoice.Currency),
                null,
                invoice.VoidReason))
            .ToArray();

        return new PaginatedResponse<InvoiceDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record ListVendorSettlementsQuery(
    string? Status, DateOnly? From, DateOnly? To, string Sort, int PageIndex, int PageSize)
    : IRequirePermission, IRequest<PaginatedResponse<SettlementDto>>
{
    public string Permission => Permissions.VendorFinanceRead;
}

public sealed class ListVendorSettlementsHandler(
    IFinanceStore finance,
    ICallerContextAccessor callers) : IRequestHandler<ListVendorSettlementsQuery, PaginatedResponse<SettlementDto>>
{
    public async Task<PaginatedResponse<SettlementDto>> Handle(ListVendorSettlementsQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var companyId = caller.RequireActiveCompanyId();

        var (items, total) = await finance.ListSettlementsAsync(
            companyId, request.Status, request.From, request.To, request.Sort, request.PageIndex, request.PageSize, cancellationToken);

        return new PaginatedResponse<SettlementDto>(
            request.PageIndex,
            request.PageSize,
            total,
            items.Select(SettlementMapping.ToDto).ToArray());
    }
}

public sealed record ListVendorTransactionsQuery(
    string? Type,
    DateTimeOffset? From,
    DateTimeOffset? To,
    Guid? OrderId,
    Guid? SettlementId,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<FinancialTransactionDto>>
{
    public string Permission => Permissions.VendorFinanceRead;
}

public sealed class ListVendorTransactionsHandler(
    IFinanceStore finance,
    ICallerContextAccessor callers) : IRequestHandler<ListVendorTransactionsQuery, PaginatedResponse<FinancialTransactionDto>>
{
    public async Task<PaginatedResponse<FinancialTransactionDto>> Handle(ListVendorTransactionsQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        var companyId = caller.RequireActiveCompanyId();

        var (items, total) = await finance.ListLedgerAsync(
            companyId, request.Type, request.From, request.To, request.OrderId, request.SettlementId,
            request.PageIndex, request.PageSize, cancellationToken);

        // A filtered window has no meaningful running balance, so it is null there (the contract says
        // returning a wrong balance is worse than returning none).
        var balanceApplies = request.OrderId is null && request.SettlementId is null;
        decimal running = 0m;
        var data = items
            .OrderBy(row => row.CreatedAt)
            .Select(row =>
            {
                running += row.Amount;
                return new FinancialTransactionDto(
                    row.Id,
                    row.CreatedAt,
                    row.Type.ToString(),
                    row.Amount,
                    row.Currency,
                    row.Amount >= 0m ? "Credit" : "Debit",
                    row.OrderId,
                    row.VendorOrderId,
                    row.SettlementId,
                    row.RefundId,
                    row.Description,
                    balanceApplies ? running : null);
            })
            .ToArray();

        return new PaginatedResponse<FinancialTransactionDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record ListAdminPaymentsQuery(
    string? Status, string? Method, Guid? OrderId, int PageIndex, int PageSize)
    : IRequirePermission, IRequest<PaginatedResponse<PaymentAdminDto>>
{
    public string Permission => Permissions.AdminFinanceRead;
}

public sealed class ListAdminPaymentsHandler(
    IFinanceStore finance) : IRequestHandler<ListAdminPaymentsQuery, PaginatedResponse<PaymentAdminDto>>
{
    public async Task<PaginatedResponse<PaymentAdminDto>> Handle(ListAdminPaymentsQuery request, CancellationToken cancellationToken)
    {
        var (items, total) = await finance.ListAllPaymentsAsync(
            request.Status, request.Method, request.OrderId, request.PageIndex, request.PageSize, cancellationToken);

        var data = items
            .Select(row => new PaymentAdminDto(
                row.Id,
                row.PaymentGroupId,
                row.OrderId,
                row.OrderNumber,
                row.Status,
                row.Method,
                new MoneyDto(row.Amount, row.Currency),
                row.CreatedAt,
                row.PaidAt,
                row.ProviderReference,
                row.TransferReference,
                row.ReceivedById))
            .ToArray();

        return new PaginatedResponse<PaymentAdminDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record ListAdminSettlementsQuery(
    Guid? CompanyId, string? Status, DateOnly? From, DateOnly? To, string Sort, int PageIndex, int PageSize)
    : IRequirePermission, IRequest<PaginatedResponse<SettlementDto>>
{
    public string Permission => Permissions.AdminFinanceRead;
}

public sealed class ListAdminSettlementsHandler(
    IFinanceStore finance) : IRequestHandler<ListAdminSettlementsQuery, PaginatedResponse<SettlementDto>>
{
    public async Task<PaginatedResponse<SettlementDto>> Handle(ListAdminSettlementsQuery request, CancellationToken cancellationToken)
    {
        var (items, total) = await finance.ListSettlementsAsync(
            request.CompanyId, request.Status, request.From, request.To, request.Sort,
            request.PageIndex, request.PageSize, cancellationToken);

        return new PaginatedResponse<SettlementDto>(
            request.PageIndex, request.PageSize, total, items.Select(SettlementMapping.ToDto).ToArray());
    }
}

/// <summary>`POST /admin/settlements` — a Draft for one company and period. Approval stays a later slice.</summary>
public sealed record CreateSettlementCommand(Guid CompanyId, DateOnly PeriodFrom, DateOnly PeriodTo)
    : IRequirePermission, IRequest<SettlementDto>
{
    public string Permission => Permissions.AdminFinanceWrite;
}

public sealed class CreateSettlementValidator : AbstractValidator<CreateSettlementCommand>
{
    public CreateSettlementValidator()
    {
        RuleFor(x => x.CompanyId).NotEmpty();
        RuleFor(x => x.PeriodTo).GreaterThanOrEqualTo(x => x.PeriodFrom);
    }
}

public sealed class CreateSettlementHandler(
    IFinanceStore finance,
    ICompanyStore companies,
    TimeProvider clock) : IRequestHandler<CreateSettlementCommand, SettlementDto>
{
    public async Task<SettlementDto> Handle(CreateSettlementCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        var company = await companies.FindByIdAsync(request.CompanyId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        if (await finance.FindSettlementForPeriodAsync(
                company.Id, request.PeriodFrom, request.PeriodTo, cancellationToken) is not null)
        {
            throw new BusinessRuleException(ErrorCodes.SettlementPeriodExists);
        }

        var totals = await finance.SumLedgerForPeriodAsync(
            company.Id, request.PeriodFrom, request.PeriodTo, cancellationToken);

        var number = "ST-" + now.Year + "-" + await finance.NextSequenceAsync("settlement_numbers", cancellationToken);
        var settlement = Settlement.Draft(
            number,
            company.Id,
            request.PeriodFrom,
            request.PeriodTo,
            totals.Sales,
            totals.Commission,
            totals.Refunds,
            totals.Adjustments,
            "EGP",
            now);

        await finance.AddSettlementAsync(settlement, cancellationToken);
        await finance.SaveChangesAsync(cancellationToken);

        return SettlementMapping.ToDto(settlement);
    }
}

internal static class SettlementMapping
{
    public static SettlementDto ToDto(Settlement settlement) =>
        new(
            settlement.Id,
            settlement.CompanyId,
            settlement.PeriodStart,
            settlement.PeriodEnd,
            settlement.Status.ToString(),
            settlement.GrossSales,
            settlement.CommissionTotal,
            settlement.RefundTotal,
            settlement.AdjustmentTotal,
            settlement.NetPayable,
            settlement.Currency,
            settlement.ApprovedAt,
            settlement.PaidAt,
            settlement.PaymentReference);
}
