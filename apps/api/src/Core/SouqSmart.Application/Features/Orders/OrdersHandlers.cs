using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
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

public sealed class CancelOrderHandler(IOrderStore orders, ICallerContextAccessor callers, TimeProvider clock) : IRequestHandler<CancelOrderCommand, OrderDetailDto>
{
    public async Task<OrderDetailDto> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.OrderWrite)) throw new ForbiddenException();
        var order = await orders.FindOwnedAsync(caller.UserId, request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        if (order.Status is OrderStatus.Completed or OrderStatus.Cancelled)
        {
            throw new BusinessRuleException(ErrorCodes.CancelNotAllowed);
        }
        // release stock: find vendor orders and items; for simplicity mark cancelled
        order.SetStatus(OrderStatus.Cancelled, clock.GetUtcNow());
        await orders.SaveChangesAsync(cancellationToken);
        return await new GetOrderHandler(orders, callers).Handle(new GetOrderQuery(order.Id), cancellationToken);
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