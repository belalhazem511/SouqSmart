using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Orders;

public sealed record ListOrdersQuery(
    string? Status,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Query,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<OrderSummaryDto>>;

public sealed class ListOrdersHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<ListOrdersQuery, PaginatedResponse<OrderSummaryDto>>
{
    public async Task<PaginatedResponse<OrderSummaryDto>> Handle(ListOrdersQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.OrderRead)) throw new ForbiddenException();
        var (items, total) = await orders.ListCustomerAsync(caller.UserId, request.Status, request.From, request.To, request.Query, request.Sort ?? "placedAt:desc", request.PageIndex, request.PageSize, cancellationToken);
        var data = items.Select(o => new OrderSummaryDto(o.Id, o.OrderNumber, o.Status.ToString(), o.PlacedAt, 0, new MoneyDto(o.GrandTotal, o.Currency), 0, "Pending", o.Status == OrderStatus.PendingPayment, false)).ToArray();
        return new PaginatedResponse<OrderSummaryDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record GetOrderQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<OrderDetailDto>;

public sealed class GetOrderHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<GetOrderQuery, OrderDetailDto>
{
    public async Task<OrderDetailDto> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.OrderRead)) throw new ForbiddenException();
        var order = await orders.FindOwnedAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var items = await orders.ListOrderItemsAsync(order.Id, cancellationToken);
        var vendorOrders = await orders.ListVendorOrdersByOrderAsync(order.Id, cancellationToken);
        return new OrderDetailDto(
            new OrderSummaryDto(order.Id, order.OrderNumber, order.Status.ToString(), order.PlacedAt, items.Count, new MoneyDto(order.GrandTotal, order.Currency), vendorOrders.Count, "Pending", order.Status == OrderStatus.PendingPayment, false),
            items.Select(i => new OrderItemDto(i.Id, i.VendorOrderId, i.ProductId, i.ProductVariantId, i.ProductNameAr, i.ProductNameEn, i.VariantNameAr, i.VariantNameEn, i.Sku, i.UnitPrice, i.Quantity, i.DiscountAmount, i.TaxAmount, i.LineTotal, i.Currency, i.Status.ToString())).ToArray(),
            vendorOrders.Select(v => new VendorOrderSummaryDto(v.Id, v.VendorOrderNumber, v.CompanyId, v.Status.ToString(), v.Subtotal, v.CommissionTotal, v.VendorPayableTotal, v.ShippedAt, v.DeliveredAt)).ToArray(),
            new OrderTotalsDto(order.Subtotal, order.DiscountTotal, order.TaxTotal, order.ShippingTotal, order.GrandTotal, order.Currency),
            order.ShippingAddressSnapshot,
            "Pending",
            []);
    }
}

public sealed record CancelOrderCommand(Guid Id, string? Reason) : IRequireAuthenticatedCaller, IRequest<OrderDetailDto>;

public sealed class CancelOrderHandler(IOrderStore orders, IOffersStore offers, IStockStore stock, ICallerContextAccessor callers, TimeProvider clock) : IRequestHandler<CancelOrderCommand, OrderDetailDto>
{
    public async Task<OrderDetailDto> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.OrderWrite)) throw new ForbiddenException();
        var order = await orders.FindOwnedAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        // The contract allows a customer cancel only before payment; after that the return/refund path owns it.
        if (order.Status != OrderStatus.PendingPayment)
        {
            throw new BusinessRuleException(ErrorCodes.CancelNotAllowed);
        }

        var now = clock.GetUtcNow();

        // Status claim, stock restore, vendor cancels and history are one transaction.
        await using var transaction = await orders.BeginTransactionAsync(cancellationToken);

        // One conditional claim makes the cancel exactly-once (RACE-17): the expiry sweep and a second
        // cancel lose here, so only the winner restores stock and writes the history rows.
        if (!await orders.TryMarkOrderCancelledAsync(order.Id, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.CancelNotAllowed);
        }

        var items = await orders.ListOrderItemsAsync(order.Id, cancellationToken);
        foreach (var item in items)
        {
            if (item.SellerOfferId is not { } sellerOfferId) continue;
            var offerRow = await offers.FindPurchasableOfferAsync(sellerOfferId, cancellationToken);
            if (offerRow is null) continue;
            await stock.TryRecordStockAsync(offerRow.Inventory, item.Quantity, InventoryTransactionType.Return, "Order cancelled", caller.UserId, "Order", order.Id, now, cancellationToken);
        }
        var vendorOrders = await orders.ListVendorOrdersByOrderAsync(order.Id, cancellationToken);
        foreach (var vendorOrder in vendorOrders)
        {
            if (vendorOrder.Status is not (VendorOrderStatus.PendingPayment or VendorOrderStatus.Paid))
            {
                continue;
            }

            if (await orders.TryTransitionVendorOrderAsync(
                    vendorOrder.Id,
                    vendorOrder.CompanyId,
                    vendorOrder.Status.ToString(),
                    VendorOrderStatus.Cancelled.ToString(),
                    now,
                    request.Reason,
                    cancellationToken))
            {
                await orders.AddStatusHistoryAsync(
                    OrderStatusHistory.ForVendorOrder(
                        vendorOrder.Id,
                        vendorOrder.Status.ToString(),
                        VendorOrderStatus.Cancelled.ToString(),
                        caller.UserId,
                        request.Reason,
                        now),
                    cancellationToken);
            }
        }

        await orders.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await new GetOrderHandler(orders, callers).Handle(new GetOrderQuery(order.Id), cancellationToken);
    }
}

/// <summary>
/// The payment-window sweep. <paramref name="FailAfterOrders"/> is a test seam that simulates a
/// crash mid-batch; production callers never set it.
/// </summary>
public sealed record ExpireUnpaidOrdersCommand(int BatchSize, int? FailAfterOrders = null)
    : IInternalSystemRequest, IRequest<int>;

public sealed class ExpireUnpaidOrdersHandler(IOrderStore orders, IOffersStore offers, IStockStore stock, TimeProvider clock) : IRequestHandler<ExpireUnpaidOrdersCommand, int>
{
    public async Task<int> Handle(ExpireUnpaidOrdersCommand request, CancellationToken cancellationToken)
    {
        var cutoff = clock.GetUtcNow().AddMinutes(-30);
        var due = await orders.ListPendingPaymentOrdersOlderThanAsync(cutoff, cancellationToken);
        var count = 0;
        foreach (var order in due.Take(request.BatchSize))
        {
            var now = clock.GetUtcNow();

            // One transaction per order: a crash leaves the swept orders whole and the rest for the next pass.
            await using var transaction = await orders.BeginTransactionAsync(cancellationToken);

            // Same claim as the customer cancel: cancel-vs-expiry restores stock exactly once.
            if (!await orders.TryMarkOrderCancelledAsync(order.Id, now, cancellationToken))
            {
                continue;
            }

            var items = await orders.ListOrderItemsAsync(order.Id, cancellationToken);
            foreach (var item in items)
            {
                if (item.SellerOfferId is not { } sellerOfferId) continue;
                var offerRow = await offers.FindPurchasableOfferAsync(sellerOfferId, cancellationToken);
                if (offerRow is null) continue;
                await stock.TryRecordStockAsync(offerRow.Inventory, item.Quantity, InventoryTransactionType.Return, "Payment window expired", null, "Order", order.Id, now, cancellationToken);
            }
            var vendorOrders = await orders.ListVendorOrdersByOrderAsync(order.Id, cancellationToken);
            foreach (var vendorOrder in vendorOrders)
            {
                if (vendorOrder.Status is not (VendorOrderStatus.PendingPayment or VendorOrderStatus.Paid))
                {
                    continue;
                }

                if (await orders.TryTransitionVendorOrderAsync(
                        vendorOrder.Id,
                        vendorOrder.CompanyId,
                        vendorOrder.Status.ToString(),
                        VendorOrderStatus.Cancelled.ToString(),
                        now,
                        "Payment window expired",
                        cancellationToken))
                {
                    await orders.AddStatusHistoryAsync(
                        OrderStatusHistory.ForVendorOrder(
                            vendorOrder.Id,
                            vendorOrder.Status.ToString(),
                            VendorOrderStatus.Cancelled.ToString(),
                            null,
                            "Payment window expired",
                            now),
                        cancellationToken);
                }
            }
            await orders.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            count++;

            if (request.FailAfterOrders is { } limit && count >= limit)
            {
                throw new InvalidOperationException("Injected payment-window sweep failure.");
            }
        }
        return count;
    }
}

public sealed record OrderTrackingQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<OrderTrackingDto>;

public sealed class OrderTrackingHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<OrderTrackingQuery, OrderTrackingDto>
{
    public async Task<OrderTrackingDto> Handle(OrderTrackingQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.OrderRead)) throw new ForbiddenException();
        var order = await orders.FindOwnedAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var vendorOrders = await orders.ListVendorOrdersByOrderAsync(order.Id, cancellationToken);
        return new OrderTrackingDto(order.Id, order.Status.ToString(), vendorOrders.Select(v => new VendorOrderSummaryDto(v.Id, v.VendorOrderNumber, v.CompanyId, v.Status.ToString(), v.Subtotal, v.CommissionTotal, v.VendorPayableTotal, v.ShippedAt, v.DeliveredAt)).ToArray(), order.UpdatedAt ?? order.CreatedAt);
    }
}