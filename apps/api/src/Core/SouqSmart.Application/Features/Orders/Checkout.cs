using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Application.Features.Shopping;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Orders;

public sealed record ValidateCheckoutCommand(Guid? AddressId, string? PaymentMethod, string? CouponCode)
    : IRequireAuthenticatedCaller, IRequest<CheckoutValidationDto>;

public sealed class ValidateCheckoutValidator : AbstractValidator<ValidateCheckoutCommand>
{
    public ValidateCheckoutValidator()
    {
        RuleFor(x => x.PaymentMethod).Must(m => m is null || new[] { "Card", "Wallet", "BankTransfer", "Cod" }.Contains(m));
    }
}

public sealed class ValidateCheckoutHandler(
    ICartStore carts,
    IOrderStore orders,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<ValidateCheckoutCommand, CheckoutValidationDto>
{
    public async Task<CheckoutValidationDto> Handle(ValidateCheckoutCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.CartRead)) throw new ForbiddenException();

        var cart = await carts.FindActiveUserCartAsync(caller.UserId, cancellationToken);
        if (cart is null)
        {
            return new CheckoutValidationDto(false, [], new CartSummaryDtoForCheckout(0, 0, 0, 0, "EGP"), ["CART_EMPTY"], [], 900);
        }

        var items = await carts.ListItemsAsync(cart.Id, cancellationToken);
        if (items.Count == 0)
        {
            return new CheckoutValidationDto(false, [], new CartSummaryDtoForCheckout(0, 0, 0, 0, "EGP"), ["CART_EMPTY"], [], 900);
        }

        var rows = await carts.LoadOfferRowsAsync(items.Select(i => i.SellerOfferId).Distinct().ToArray(), cancellationToken);
        var byOffer = rows.ToDictionary(r => r.Offer.Id);

        var validationItems = new List<CheckoutValidationItemDto>();
        var blockers = new List<string>();
        var priceChanges = new List<string>();
        decimal subtotal = 0m;

        foreach (var item in items)
        {
            if (!byOffer.TryGetValue(item.SellerOfferId, out var row))
            {
                validationItems.Add(new CheckoutValidationItemDto(item.Id, item.SellerOfferId, false, item.UnitPriceSnapshot, item.Quantity, 0m, [ErrorCodes.CartItemUnavailable]));
                blockers.Add(ErrorCodes.CartItemUnavailable);
                continue;
            }

            var purchasable = row.Offer.Status == OfferStatus.Active && row.Offer.ArchivedAt is null
                && row.Product.Status == ProductStatus.Published && row.Product.ArchivedAt is null
                && row.Variant.Status == ProductVariantStatus.Active && row.Variant.ArchivedAt is null
                && row.Company.Status == CompanyStatus.Approved && !row.Company.SellingPaused;

            var issues = new List<string>();
            if (!purchasable) { issues.Add(ErrorCodes.CartItemUnavailable); blockers.Add(ErrorCodes.CartItemUnavailable); }
            var available = row.Inventory is null ? 0 : row.Inventory.QuantityOnHand - row.Inventory.QuantityReserved;
            if (item.Quantity > available) { issues.Add(ErrorCodes.OutOfStock); blockers.Add(ErrorCodes.OutOfStock); }
            if (row.Offer.Price != item.UnitPriceSnapshot) { issues.Add(ErrorCodes.PriceChanged); priceChanges.Add(row.Offer.Id.ToString()); }

            var lineTotal = Math.Round(row.Offer.Price * item.Quantity, 2, MidpointRounding.AwayFromZero);
            if (purchasable && issues.Count == 0) subtotal += lineTotal;

            validationItems.Add(new CheckoutValidationItemDto(item.Id, item.SellerOfferId, purchasable && issues.Count == 0, row.Offer.Price, item.Quantity, lineTotal, issues));
        }

        var discount = 0m;
        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            var coupon = await carts.FindCouponByCodeAsync(Coupon.Normalize(request.CouponCode), cancellationToken);
            if (coupon is null) { blockers.Add(ErrorCodes.CouponInvalid); }
            else
            {
                try { discount = coupon.ValidateFor(clock.GetUtcNow(), subtotal, 0); }
                catch (BusinessRuleException) { blockers.Add(ErrorCodes.CouponInvalid); }
            }
        }

        var grandTotal = Math.Max(0m, subtotal - discount);
        var valid = blockers.Count == 0;
        var shippingOptions = await orders.ListShippingRatesAsync("Cairo", "Cairo", cancellationToken);
        // ignore result for validation body

        return new CheckoutValidationDto(
            valid,
            validationItems,
            new CartSummaryDtoForCheckout(items.Sum(i => i.Quantity), subtotal, discount, grandTotal, cart.Currency),
            blockers.Distinct().ToArray(),
            priceChanges,
            900);
    }
}

public sealed record ShippingOptionsCommand(Guid? AddressId, IReadOnlyList<Guid>? CartItemIds)
    : IRequireAuthenticatedCaller, IRequest<IReadOnlyList<ShippingOptionDto>>;

public sealed class ShippingOptionsHandler(
    IOrderStore orders,
    ICallerContextAccessor callers) : IRequestHandler<ShippingOptionsCommand, IReadOnlyList<ShippingOptionDto>>
{
    public async Task<IReadOnlyList<ShippingOptionDto>> Handle(ShippingOptionsCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.CartRead)) throw new ForbiddenException();

        var rates = await orders.ListShippingRatesAsync("Cairo", "Cairo", cancellationToken);
        return rates.Select(r => new ShippingOptionDto(
            r.Id, null, null, null, r.Method.ToString(), r.BaseFee, r.MinDays, r.MaxDays,
            r.FreeAbove.HasValue, true)).ToArray();
    }
}

public sealed record ConfirmCheckoutCommand(
    Guid? AddressId,
    string? ShippingRateId,
    string PaymentMethod,
    string? CouponCode,
    string? Notes,
    decimal ExpectedGrandTotal,
    string IdempotencyKey) : IRequireAuthenticatedCaller, IRequest<CheckoutConfirmationDto>;

public sealed class ConfirmCheckoutValidator : AbstractValidator<ConfirmCheckoutCommand>
{
    public ConfirmCheckoutValidator()
    {
        RuleFor(x => x.PaymentMethod).Must(m => new[] { "Card", "Wallet", "BankTransfer", "Cod" }.Contains(m));
        RuleFor(x => x.IdempotencyKey).NotEmpty();
        RuleFor(x => x.ExpectedGrandTotal).GreaterThanOrEqualTo(0);
    }
}

public sealed class ConfirmCheckoutHandler(
    ICartStore carts,
    IOrderStore orders,
    IIdentityStore identity,
    IMediator mediator,
    ICallerContextAccessor callers,
    TimeProvider clock,
    ICheckoutFaultInjector faultInjector) : IRequestHandler<ConfirmCheckoutCommand, CheckoutConfirmationDto>
{
    public async Task<CheckoutConfirmationDto> Handle(ConfirmCheckoutCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.CartWrite)) throw new ForbiddenException();

        var now = clock.GetUtcNow();
        var scope = "checkout.confirm";
        var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.IdempotencyKey))).ToLowerInvariant();
        var requestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request)))).ToLowerInvariant();

        await using var transaction = await orders.BeginTransactionAsync(cancellationToken);

        // Serialize every retry of this key (RACE-03). The wait ends when the first request commits,
        // so the retries replay one stored result instead of racing to write their own order.
        await orders.AcquireCheckoutLockAsync(keyHash, cancellationToken);

        var existing = await orders.FindIdempotencyAsync(scope, keyHash, cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestHash != requestHash) throw new BusinessRuleException(ErrorCodes.IdempotencyKeyReused);
            if (existing.Status == IdempotencyStatus.Completed && existing.ResponseBody is not null)
            {
                return JsonSerializer.Deserialize<CheckoutConfirmationDto>(existing.ResponseBody)!;
            }

            // An abandoned in-flight row only exists after a crash; the key never commits a second order.
            throw new BusinessRuleException(ErrorCodes.IdempotencyInProgress);
        }

        var record = IdempotencyRecord.Create(scope, keyHash, requestHash, TimeSpan.FromHours(24), now);
        await orders.AddIdempotencyAsync(record, cancellationToken);
        await orders.SaveChangesAsync(cancellationToken);

        // Load cart
        var cart = await carts.FindActiveUserCartAsync(caller.UserId, cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.CartEmpty);
        var cartItems = await carts.ListItemsAsync(cart.Id, cancellationToken);
        if (cartItems.Count == 0) throw new BusinessRuleException(ErrorCodes.CartEmpty);

        // A cart converts exactly once. The conditional update is the claim: concurrent checkouts
        // with different keys block on the row, and every loser stops before reserving any stock.
        if (!await carts.TryMarkConvertedAsync(cart.Id, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.CartEmpty);
        }

        var offerRows = await carts.LoadOfferRowsAsync(cartItems.Select(i => i.SellerOfferId).Distinct().ToArray(), cancellationToken);
        var byOffer = offerRows.ToDictionary(r => r.Offer.Id);

        // Validate + reserve
        var reservationIds = new List<Guid>();
        decimal subtotal = 0m;
        var vendorGroups = new Dictionary<Guid, List<(CartItem Item, CartOfferRow Row)>>();

        // Reserving in one global order (the offer id) gives every checkout the same lock order, so
        // two carts with the same items in opposite order can never deadlock on the inventory rows.
        foreach (var item in cartItems.OrderBy(item => item.SellerOfferId))
        {
            if (!byOffer.TryGetValue(item.SellerOfferId, out var row)) throw new BusinessRuleException(ErrorCodes.CartItemUnavailable);
            CartAccess.EnsurePurchasable(row);
            CartAccess.EnsureQuantity(row, item.Quantity);

            // price check against snapshot
            if (row.Offer.Price != item.UnitPriceSnapshot)
            {
                throw new BusinessRuleException(ErrorCodes.PriceChanged);
            }

            // The hold has its own internal code for "the conditional update found fewer units".
            // The checkout contract has one stock code (409 OUT_OF_STOCK), so a caller never learns
            // which of the two paths lost the race: the read above, or the conditional update here.
            ReservationDto reservation;
            try
            {
                reservation = await mediator.Send(
                    new ReserveStockCommand(row.Offer.Id, item.Quantity, item.Id.ToString(), null), cancellationToken);
            }
            catch (BusinessRuleException exception) when (exception.Code == ErrorCodes.InsufficientStock)
            {
                throw new BusinessRuleException(ErrorCodes.OutOfStock);
            }

            reservationIds.Add(reservation.Id);

            var lineTotal = Math.Round(row.Offer.Price * item.Quantity, 2, MidpointRounding.AwayFromZero);
            subtotal += lineTotal;
            if (!vendorGroups.TryGetValue(row.Company.Id, out var list))
            {
                list = new List<(CartItem, CartOfferRow)>();
                vendorGroups[row.Company.Id] = list;
            }
            list.Add((item, row));
        }

        faultInjector.ThrowIfRequested("after-reserve");

        // Coupon
        Guid? couponId = cart.CouponId;
        string? couponCode = null;
        decimal discount = 0m;
        Coupon? coupon = null;
        if (couponId is { } cid)
        {
            coupon = await carts.FindCouponAsync(cid, cancellationToken);
            if (coupon is not null)
            {
                var redemptions = await carts.CountCouponUsagesAsync(coupon.Id, caller.UserId, cancellationToken);
                discount = coupon.ValidateFor(now, subtotal, redemptions);
                couponCode = coupon.Code;
            }
        }
        if (!string.IsNullOrWhiteSpace(request.CouponCode) && coupon is null)
        {
            var c = await carts.FindCouponByCodeAsync(Coupon.Normalize(request.CouponCode), cancellationToken);
            if (c is not null)
            {
                coupon = c;
                couponId = c.Id;
                var redemptions = await carts.CountCouponUsagesAsync(c.Id, caller.UserId, cancellationToken);
                discount = c.ValidateFor(now, subtotal, redemptions);
                couponCode = c.Code;
            }
        }

        var grandTotal = Math.Max(0m, subtotal - discount);
        if (request.ExpectedGrandTotal != 0m && Math.Abs(request.ExpectedGrandTotal - grandTotal) > 0.001m)
        {
            // The surrounding transaction owns the reservations: the rollback releases them, so this
            // path can never leak a hold by releasing and then rolling the release back.
            throw new BusinessRuleException(ErrorCodes.PriceChanged);
        }

        // Coupon cap conditional increment
        if (coupon is not null)
        {
            var affected = await orders.TryIncrementCouponAsync(coupon.Id, caller.UserId, cancellationToken);
            if (affected == 0) throw new BusinessRuleException(ErrorCodes.CouponExhausted);
        }

        // Create order number
        var orderNumber = "SS-" + now.Year + "-" + await orders.NextSequenceAsync("order_numbers", cancellationToken);

        // Create vendor orders
        var vendorOrders = new List<VendorOrder>();
        var orderItems = new List<OrderItem>();
        var history = new List<OrderStatusHistory>();

        var addressSnapshot = request.AddressId.HasValue ? JsonSerializer.Serialize(new { addressId = request.AddressId }) : "{}";

        var order = Order.Create(
            orderNumber,
            caller.UserId,
            (await identity.FindCustomerProfileAsync(caller.UserId, cancellationToken)
                ?? throw new BusinessRuleException(ErrorCodes.NotFound)).Id,
            "EGP",
            subtotal,
            discount,
            0m,
            0m,
            grandTotal,
            couponId,
            couponCode,
            addressSnapshot,
            null,
            request.Notes,
            record.Id,
            now);

        await orders.AddAsync(order, cancellationToken);

        foreach (var (companyId, lines) in vendorGroups)
        {
            var vendorSubtotal = lines.Sum(l => Math.Round(l.Row.Offer.Price * l.Item.Quantity, 2, MidpointRounding.AwayFromZero));
            var vendorDiscount = 0m; // simplified
            var voNumber = orderNumber + "-V" + (vendorOrders.Count + 1).ToString("D2");
            var vo = VendorOrder.Create(
                order.Id,
                companyId,
                voNumber,
                "EGP",
                vendorSubtotal,
                vendorDiscount,
                0m,
                0m,
                0m,
                vendorSubtotal - vendorDiscount,
                vendorSubtotal - vendorDiscount,
                now);
            vendorOrders.Add(vo);

            foreach (var (item, row) in lines)
            {
                var lineTotal = Math.Round(row.Offer.Price * item.Quantity, 2, MidpointRounding.AwayFromZero);
                var oi = OrderItem.Create(
                    order.Id,
                    vo.Id,
                    row.Offer.Id,
                    row.Product.Id,
                    row.Variant.Id,
                    row.Variant.NameAr,
                    row.Variant.NameEn,
                    row.Variant.NameAr,
                    row.Variant.NameEn,
                    row.Variant.Sku,
                    "{}",
                    row.Offer.Price,
                    item.Quantity,
                    0m,
                    null,
                    0m,
                    null,
                    0m,
                    lineTotal,
                    "EGP");
                orderItems.Add(oi);
            }
        }

        await orders.AddRangeAsync(vendorOrders, orderItems, history, cancellationToken);

        // Payment group + payment
        var groupNumber = "PG-" + orderNumber;
        var paymentGroup = PaymentGroup.Create(groupNumber, order.Id, grandTotal, "EGP", now);
        await orders.AddPaymentGroupAsync(paymentGroup, cancellationToken);

        var method = Enum.Parse<PaymentMethod>(request.PaymentMethod, true);
        var payment = Payment.Create(paymentGroup.Id, method, grandTotal, "EGP", now);
        await orders.AddPaymentAsync(payment, cancellationToken);

        // Coupon usage
        if (coupon is not null && couponId.HasValue)
        {
            var usage = CouponUsage.Create(coupon.Id, caller.UserId, order.Id, discount, now);
            await orders.AddCouponUsageAsync(usage, cancellationToken);
        }

        // Confirm reservations. A hold that expired while this checkout ran returns false: the
        // units are already back on sale, so the whole checkout rolls back (no order, no stock).
        foreach (var rid in reservationIds)
        {
            if (!await mediator.Send(new ConfirmStockReservationCommand(rid), cancellationToken))
            {
                throw new BusinessRuleException(ErrorCodes.Conflict);
            }
        }

        // History
        history.Add(OrderStatusHistory.ForOrder(order.Id, "PendingPayment", "PendingPayment", caller.UserId, null, now));
        foreach (var vo in vendorOrders)
        {
            history.Add(OrderStatusHistory.ForVendorOrder(vo.Id, "PendingPayment", "PendingPayment", caller.UserId, null, now));
        }

        await orders.SaveChangesAsync(cancellationToken);

        // Complete idempotency
        var response = new CheckoutConfirmationDto(
            order.Id,
            order.OrderNumber,
            order.Status.ToString(),
            grandTotal,
            paymentGroup.Id,
            now.AddMinutes(15),
            vendorOrders.Select(v => new VendorOrderSummaryDto(v.Id, v.VendorOrderNumber, v.CompanyId, v.Status.ToString(), v.Subtotal, v.CommissionTotal, v.VendorPayableTotal, v.ShippedAt, v.DeliveredAt)).ToArray());

        record.Complete(201, JsonSerializer.Serialize(response), "Order", order.Id, now);
        await orders.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return response;
    }

}
