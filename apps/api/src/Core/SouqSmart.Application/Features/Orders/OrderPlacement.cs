using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Orders;

/// <summary>One line of a placed order. `StockOfferId` is null for a quotation service line.</summary>
internal sealed record OrderPlacementLine(
    Guid CompanyId,
    Guid? SellerOfferId,
    Guid? StockOfferId,
    Guid? ProductId,
    Guid? ProductVariantId,
    string ProductNameAr,
    string ProductNameEn,
    string VariantNameAr,
    string VariantNameEn,
    string Sku,
    decimal UnitPrice,
    int Quantity,
    decimal DiscountAmount,
    decimal LineTotal,
    string Currency,
    string? ReservationReference);

internal sealed record OrderPlacementInput(
    Guid CustomerUserId,
    Guid CustomerProfileId,
    string Currency,
    IReadOnlyList<OrderPlacementLine> Lines,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal ShippingTotal,
    decimal GrandTotal,
    Guid? CouponId,
    string? CouponCodeSnapshot,
    Coupon? Coupon,
    string ShippingAddressSnapshot,
    string? BillingAddressSnapshot,
    string? CustomerNote,
    Guid? IdempotencyRecordId,
    PaymentMethod? InitialPaymentMethod,
    Guid? ActorUserId,
    bool RecordInitialHistory,
    DateTimeOffset Now);

internal sealed record OrderPlacementResult(
    Order Order,
    PaymentGroup PaymentGroup,
    IReadOnlyList<VendorOrder> VendorOrders);

/// <summary>
/// The one order-creation path shared by checkout (S7) and quotation acceptance (S9, INV-53). The
/// caller already opened the transaction and claimed its idempotency key; this service reserves
/// stock in one global offer order (RACE-01/deadlock safety), then builds the order, vendor orders,
/// items, payment group and history, confirms the holds and saves — all inside that transaction, so
/// any failure rolls everything back and no hold leaks.
/// </summary>
internal static class OrderPlacement
{
    /// <summary>
    /// Takes one hold per line that needs stock, in one global offer-id order, so two orders with the
    /// same items in opposite order can never deadlock on the inventory rows. The transaction owns
    /// the holds: any later failure rolls them back.
    /// </summary>
    public static async Task<IReadOnlyList<Guid>> ReserveAsync(
        IMediator mediator,
        IReadOnlyList<OrderPlacementLine> lines,
        CancellationToken cancellationToken)
    {
        var reservationIds = new List<Guid>();

        foreach (var line in lines
                     .Where(line => line.StockOfferId is not null)
                     .OrderBy(line => line.StockOfferId!.Value))
        {
            ReservationDto reservation;
            try
            {
                reservation = await mediator.Send(
                    new ReserveStockCommand(
                        line.StockOfferId!.Value,
                        line.Quantity,
                        line.ReservationReference ?? line.StockOfferId.Value.ToString(),
                        null),
                    cancellationToken);
            }
            catch (BusinessRuleException exception) when (exception.Code == ErrorCodes.InsufficientStock)
            {
                // The hold has its own internal code; checkout and quotation contracts answer
                // 409 OUT_OF_STOCK so a caller never learns which path lost the race.
                throw new BusinessRuleException(ErrorCodes.OutOfStock);
            }

            reservationIds.Add(reservation.Id);
        }

        return reservationIds;
    }

    /// <summary>Builds the order from the reserved lines, confirms the holds and saves.</summary>
    public static async Task<OrderPlacementResult> BuildAndSaveAsync(
        IOrderStore orders,
        IMediator mediator,
        OrderPlacementInput input,
        IReadOnlyList<Guid> reservationIds,
        CancellationToken cancellationToken)
    {
        var orderNumber = "SS-" + input.Now.Year + "-" + await orders.NextSequenceAsync("order_numbers", cancellationToken);

        var vendorOrders = new List<VendorOrder>();
        var orderItems = new List<OrderItem>();
        var history = new List<OrderStatusHistory>();

        var order = Order.Create(
            orderNumber,
            input.CustomerUserId,
            input.CustomerProfileId,
            input.Currency,
            input.Subtotal,
            input.DiscountTotal,
            input.TaxTotal,
            input.ShippingTotal,
            input.GrandTotal,
            input.CouponId,
            input.CouponCodeSnapshot,
            input.ShippingAddressSnapshot,
            input.BillingAddressSnapshot,
            input.CustomerNote,
            input.IdempotencyRecordId,
            input.Now);

        await orders.AddAsync(order, cancellationToken);

        var groups = new List<(Guid CompanyId, List<OrderPlacementLine> Lines)>();
        foreach (var line in input.Lines)
        {
            var existing = groups.FirstOrDefault(group => group.CompanyId == line.CompanyId);
            if (existing.Lines is null)
            {
                existing = (line.CompanyId, []);
                groups.Add(existing);
            }

            existing.Lines.Add(line);
        }

        var singleCompany = groups.Count == 1;

        foreach (var (companyId, lines) in groups)
        {
            var vendorSubtotal = lines.Sum(line => Math.Round(line.UnitPrice * line.Quantity, 2, MidpointRounding.AwayFromZero) - line.DiscountAmount);
            var vendorDiscount = singleCompany ? input.DiscountTotal : 0m;
            var vendorTax = singleCompany ? input.TaxTotal : 0m;
            var vendorShipping = singleCompany ? input.ShippingTotal : 0m;
            var vendorGrand = Math.Round(vendorSubtotal - vendorDiscount + vendorTax + vendorShipping, 2, MidpointRounding.AwayFromZero);

            var voNumber = orderNumber + "-V" + (vendorOrders.Count + 1).ToString("D2");
            var vo = VendorOrder.Create(
                order.Id,
                companyId,
                voNumber,
                input.Currency,
                vendorSubtotal,
                vendorDiscount,
                vendorTax,
                vendorShipping,
                0m,
                vendorGrand,
                vendorGrand,
                input.Now);
            vendorOrders.Add(vo);

            foreach (var line in lines)
            {
                var item = OrderItem.Create(
                    order.Id,
                    vo.Id,
                    line.SellerOfferId,
                    line.ProductId,
                    line.ProductVariantId,
                    line.ProductNameAr,
                    line.ProductNameEn,
                    line.VariantNameAr,
                    line.VariantNameEn,
                    line.Sku,
                    "{}",
                    line.UnitPrice,
                    line.Quantity,
                    line.DiscountAmount,
                    null,
                    0m,
                    null,
                    0m,
                    line.LineTotal,
                    line.Currency);
                orderItems.Add(item);
            }
        }

        if (input.RecordInitialHistory)
        {
            history.Add(OrderStatusHistory.ForOrder(order.Id, "PendingPayment", "PendingPayment", input.ActorUserId, null, input.Now));
            foreach (var vo in vendorOrders)
            {
                history.Add(OrderStatusHistory.ForVendorOrder(vo.Id, "PendingPayment", "PendingPayment", input.ActorUserId, null, input.Now));
            }
        }

        await orders.AddRangeAsync(vendorOrders, orderItems, history, cancellationToken);

        // Payment group + optional initial payment (checkout picks the method; quotation acceptance
        // leaves the method open until POST /payments).
        var groupNumber = "PG-" + orderNumber;
        var paymentGroup = PaymentGroup.Create(groupNumber, order.Id, input.GrandTotal, input.Currency, input.Now);
        await orders.AddPaymentGroupAsync(paymentGroup, cancellationToken);

        if (input.InitialPaymentMethod is { } method)
        {
            var payment = Payment.Create(paymentGroup.Id, method, input.GrandTotal, input.Currency, input.Now);
            await orders.AddPaymentAsync(payment, cancellationToken);
        }

        if (input.Coupon is { } coupon && input.CouponId is { } couponId)
        {
            var usage = CouponUsage.Create(coupon.Id, input.CustomerUserId, order.Id, input.DiscountTotal, input.Now);
            await orders.AddCouponUsageAsync(usage, cancellationToken);
        }

        // Confirm reservations. A hold that expired while this placement ran returns false: the units
        // are already back on sale, so the whole placement rolls back (no order, no stock).
        foreach (var rid in reservationIds)
        {
            if (!await mediator.Send(new ConfirmStockReservationCommand(rid), cancellationToken))
            {
                throw new BusinessRuleException(ErrorCodes.Conflict);
            }
        }

        await orders.SaveChangesAsync(cancellationToken);

        return new OrderPlacementResult(order, paymentGroup, vendorOrders);
    }
}
