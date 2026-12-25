using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Application.Features.Finance;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Orders;

public sealed record ListVendorOrdersQuery(
    string? Status,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Query,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<VendorOrderSummaryDto>>;

public sealed class ListVendorOrdersHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<ListVendorOrdersQuery, PaginatedResponse<VendorOrderSummaryDto>>
{
    public async Task<PaginatedResponse<VendorOrderSummaryDto>> Handle(ListVendorOrdersQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorCatalogRead)) throw new ForbiddenException();
        var companyId = caller.RequireActiveCompanyId();
        var (items, total) = await orders.ListVendorOrdersAsync(companyId, request.Status, request.From, request.To, request.Query, request.Sort ?? "placedAt:desc", request.PageIndex, request.PageSize, cancellationToken);
        var data = items.Select(v => new VendorOrderSummaryDto(v.Id, v.VendorOrderNumber, v.CompanyId, v.Status.ToString(), v.Subtotal, v.CommissionTotal, v.VendorPayableTotal, v.ShippedAt, v.DeliveredAt)).ToArray();
        return new PaginatedResponse<VendorOrderSummaryDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record GetVendorOrderQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<VendorOrderSummaryDto>;

public sealed class GetVendorOrderHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<GetVendorOrderQuery, VendorOrderSummaryDto>
{
    public async Task<VendorOrderSummaryDto> Handle(GetVendorOrderQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorCatalogRead)) throw new ForbiddenException();
        var companyId = caller.RequireActiveCompanyId();
        var vo = await orders.FindVendorOrderAsync(request.Id, companyId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        return new VendorOrderSummaryDto(vo.Id, vo.VendorOrderNumber, vo.CompanyId, vo.Status.ToString(), vo.Subtotal, vo.CommissionTotal, vo.VendorPayableTotal, vo.ShippedAt, vo.DeliveredAt);
    }
}

public sealed record UpdateVendorOrderStatusCommand(Guid Id, string Status, string? Reason) : IRequireAuthenticatedCaller, IRequest<VendorOrderSummaryDto>;

public sealed class UpdateVendorOrderStatusHandler(
    IOrderStore orders,
    IFinanceStore finance,
    ICompanyStore companies,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<UpdateVendorOrderStatusCommand, VendorOrderSummaryDto>
{
    public async Task<VendorOrderSummaryDto> Handle(UpdateVendorOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorCatalogWrite)) throw new ForbiddenException();
        var companyId = caller.RequireActiveCompanyId();

        // A paused or non-approved company cannot move a vendor order; reads stay available.
        // The pause is reported separately from a status block, as the vendor offer writes do.
        var company = await GovernanceSupport.RequireCompanyAsync(
            callers, companies, cancellationToken, forWriting: false);

        if (caller.CompanyRole is not (CompanyMembershipRole.Owner or CompanyMembershipRole.Manager))
        {
            throw new ForbiddenException();
        }

        if (company.Status != CompanyStatus.Approved)
        {
            throw new BusinessRuleException(ErrorCodes.CompanyNotActive);
        }

        if (company.SellingPaused)
        {
            throw new BusinessRuleException(ErrorCodes.SellingPaused);
        }
        var vo = await orders.FindVendorOrderAsync(request.Id, companyId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        // An unknown status string is a bad request, not a server error (S11 part 5, D).
        if (!Enum.TryParse<VendorOrderStatus>(request.Status, true, out var status) || int.TryParse(request.Status, out _))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }


        // Cash on delivery is collected at the last delivery, so its vendor order is still
        // PendingPayment while the vendor processes and ships it. Every other method must be Paid
        // first. The method comes from the stored payment of the order, never from the request.
        var group = await finance.FindPaymentGroupForOrderAsync(vo.OrderId, cancellationToken);
        var pending = group is null ? null : await finance.FindPendingPaymentAsync(group.Id, cancellationToken);
        var cashOnDelivery = pending is { Method: PaymentMethod.Cod };
        if (!vo.CanTransitionTo(status, cashOnDelivery))
        {
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }
        var now = clock.GetUtcNow();
        var fromStatus = vo.Status.ToString();

        // Transition, history and parent derivation commit together or not at all (INV-36).
        await using var transaction = await orders.BeginTransactionAsync(cancellationToken);

        // The conditional update is the state-machine guard: a concurrent cancel or a second update
        // that already moved the row makes this statement match no row, and the handler answers 409.
        if (!await orders.TryTransitionVendorOrderAsync(
                vo.Id,
                companyId,
                fromStatus,
                status.ToString(),
                now,
                request.Reason,
                cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }

        await orders.AddStatusHistoryAsync(OrderStatusHistory.ForVendorOrder(vo.Id, fromStatus, status.ToString(), caller.UserId, request.Reason, now), cancellationToken);

        // Recompute the parent order status in the same transaction (INV-36). The sibling read is
        // AsNoTracking and sees our conditional update inside the same transaction.
        var parent = await orders.FindByIdAsync(vo.OrderId, cancellationToken);
        var derived = parent?.Status ?? OrderStatus.PendingPayment;
        if (parent is not null)
        {
            var siblings = await orders.ListVendorOrdersByOrderAsync(vo.OrderId, cancellationToken);
            derived = Order.DeriveStatusFromVendorOrders(siblings.Select(s => s.Status).ToArray());
            if (parent.Status != derived)
            {
                var parentFrom = parent.Status.ToString();
                if (await orders.TryUpdateOrderStatusAsync(
                        parent.Id,
                        parentFrom,
                        derived.ToString(),
                        now,
                        cancellationToken))
                {
                    await orders.AddStatusHistoryAsync(
                        OrderStatusHistory.ForOrder(parent.Id, parentFrom, derived.ToString(), caller.UserId, request.Reason, now),
                        cancellationToken);
                }
            }
        }

        // COD is collected when the last parcel is delivered: the vendor that moved the order to
        // Delivered triggers the capture in this same transaction. The company comes from the
        // membership session, never from the body.
        if (status == VendorOrderStatus.Delivered && derived == OrderStatus.Delivered)
        {
            if (pending is { Method: PaymentMethod.Cod })
            {
                await PaymentCapture.ApplyAsync(
                    finance, orders, pending, caller.UserId, $"COD:{pending.Id}", null, now, cancellationToken);
            }
        }

        await orders.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new VendorOrderSummaryDto(vo.Id, vo.VendorOrderNumber, vo.CompanyId, status.ToString(), vo.Subtotal, vo.CommissionTotal, vo.VendorPayableTotal, vo.ShippedAt, vo.DeliveredAt);
    }
}