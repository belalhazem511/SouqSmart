using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Shopping;

/// <summary>The guest token is transport state: only its hash is stored (INV-20).</summary>
public static class CartTokens
{
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}

/// <summary>The ownership and purchasability rules every cart handler shares.</summary>
internal static class CartAccess
{
    public static void EnsureIdentity(CallerContext? caller, string? guestTokenHash)
    {
        if (caller is null && string.IsNullOrWhiteSpace(guestTokenHash))
        {
            throw new UnAuthorizedException();
        }
    }

    public static void EnsurePermission(CallerContext? caller, string permission, bool allowGuest)
    {
        if (caller is null)
        {
            if (!allowGuest)
            {
                throw new UnAuthorizedException();
            }

            return;
        }

        if (!caller.Has(permission))
        {
            throw new ForbiddenException();
        }
    }

    public static async Task<Cart?> FindAsync(
        ICartStore carts,
        Guid? userId,
        string? guestTokenHash,
        CancellationToken cancellationToken)
    {
        if (userId is { } id)
        {
            return await carts.FindActiveUserCartAsync(id, cancellationToken);
        }

        return string.IsNullOrWhiteSpace(guestTokenHash)
            ? null
            : await carts.FindActiveGuestCartAsync(guestTokenHash, cancellationToken);
    }

    public static void EnsurePurchasable(CartOfferRow row)
    {
        if (row.Offer.ArchivedAt is not null || row.Offer.Status != OfferStatus.Active)
        {
            throw new BusinessRuleException(ErrorCodes.OfferNotActive);
        }

        if (row.Product.Status != ProductStatus.Published
            || row.Product.ArchivedAt is not null
            || row.Variant.Status != ProductVariantStatus.Active
            || row.Variant.ArchivedAt is not null
            || row.Company.Status != CompanyStatus.Approved
            || row.Company.SellingPaused)
        {
            throw new BusinessRuleException(ErrorCodes.CartItemUnavailable);
        }
    }

    public static void EnsureQuantity(CartOfferRow row, int quantity)
    {
        if (quantity < row.Offer.MinOrderQuantity)
        {
            throw new BusinessRuleException(ErrorCodes.MinQuantityNotMet);
        }

        if (row.Offer.MaxOrderQuantity is { } max && quantity > max)
        {
            throw new BusinessRuleException(ErrorCodes.MaxQuantityExceeded);
        }

        var available = row.Inventory is null
            ? 0
            : row.Inventory.QuantityOnHand - row.Inventory.QuantityReserved;

        if (quantity > available)
        {
            throw new BusinessRuleException(ErrorCodes.OutOfStock);
        }
    }

    public static int Available(CartOfferRow row) =>
        row.Inventory is null ? 0 : row.Inventory.QuantityOnHand - row.Inventory.QuantityReserved;
}

/// <summary>
/// The cart read model. Availability is recomputed on every read (INV-24), and a line that cannot be
/// bought stays visible with a warning instead of vanishing.
/// </summary>
public static class CartMapping
{
    public static CartDto Build(
        Cart cart,
        IReadOnlyList<CartItem> items,
        IReadOnlyList<CartOfferRow> rows,
        Coupon? coupon)
    {
        var byOffer = rows.ToDictionary(row => row.Offer.Id);
        var lines = items.Select(item => MapItem(item, byOffer)).ToArray();

        var groups = lines
            .GroupBy(line => line.Group.CompanyId)
            .Select(group =>
            {
                var groupItems = group.Select(line => line.Item).ToArray();
                var total = Math.Round(
                    group.Where(line => line.Item.IsAvailable).Sum(line => line.Item.LineTotal.Amount),
                    2,
                    MidpointRounding.AwayFromZero);

                return new CartGroupDto(
                    group.Key,
                    group.First().Group.CompanySlug,
                    group.First().Group.CompanyNameAr,
                    group.First().Group.CompanyNameEn,
                    groupItems,
                    new MoneyDto(total, groupItems[0].LineTotal.Currency),
                    groupItems.All(item => item.IsAvailable));
            })
            .OrderBy(group => group.CompanyNameEn, StringComparer.Ordinal)
            .ToArray();

        var subtotal = Math.Round(
            lines.Where(line => line.Item.IsAvailable).Sum(line => line.Item.LineTotal.Amount),
            2,
            MidpointRounding.AwayFromZero);

        var discount = coupon?.ComputeDiscount(subtotal) ?? 0m;
        var currency = cart.Currency;

        return new CartDto(
            cart.Id,
            cart.UserAccountId is null ? "Guest" : "User",
            groups,
            coupon is null
                ? null
                : new AppliedCouponDto(
                    coupon.Id,
                    coupon.Code,
                    coupon.DiscountType.ToString(),
                    coupon.DiscountValue,
                    Money(discount, currency)),
            new CartSummaryDto(
                items.Sum(item => item.Quantity),
                Money(subtotal, currency),
                Money(discount, currency),
                null,
                null,
                Money(Math.Max(0m, subtotal - discount), currency),
                currency),
            lines.SelectMany(line => line.Warnings).ToArray(),
            cart.UpdatedAt,
            cart.Version);
    }

    public static CartDto Empty() => new(
        Guid.Empty,
        "Guest",
        [],
        null,
        new CartSummaryDto(0, Money(0m, "EGP"), Money(0m, "EGP"), null, null, Money(0m, "EGP"), "EGP"),
        [],
        null,
        0);

    /// <summary>Loads the stored rows and builds the DTO; shared by every cart handler.</summary>
    public static async Task<CartDto> LoadAsync(
        ICartStore carts,
        Cart cart,
        CancellationToken cancellationToken)
    {
        var items = await carts.ListItemsAsync(cart.Id, cancellationToken);
        var rows = await carts.LoadOfferRowsAsync(
            items.Select(item => item.SellerOfferId).Distinct().ToArray(),
            cancellationToken);
        var coupon = cart.CouponId is { } couponId
            ? await carts.FindCouponAsync(couponId, cancellationToken)
            : null;

        return Build(cart, items, rows, coupon);
    }

    private static (CartItemDto Item, CartGroupDto Group, CartWarningDto[] Warnings) MapItem(
        CartItem item,
        IReadOnlyDictionary<Guid, CartOfferRow> byOffer)
    {
        if (!byOffer.TryGetValue(item.SellerOfferId, out var row))
        {
            var missing = new CartItemDto(
                item.Id, item.SellerOfferId, Guid.Empty, Guid.Empty, string.Empty, string.Empty, string.Empty,
                Money(item.UnitPriceSnapshot, item.Currency),
                item.Quantity,
                Money(item.UnitPriceSnapshot * item.Quantity, item.Currency),
                1, null, 0, false, ErrorCodes.CartItemUnavailable);

            return (missing, UnknownGroup(), [Warning(ErrorCodes.CartItemUnavailable, item.Id)]);
        }

        var offerUsable = row.Offer.Status == OfferStatus.Active && row.Offer.ArchivedAt is null;
        var productUsable = row.Product.Status == ProductStatus.Published && row.Product.ArchivedAt is null;
        var variantUsable = row.Variant.Status == ProductVariantStatus.Active && row.Variant.ArchivedAt is null;
        var companyUsable = row.Company.Status == CompanyStatus.Approved && !row.Company.SellingPaused;
        var available = CartAccess.Available(row);

        var warnings = new List<CartWarningDto>();
        string? blocking = null;

        if (!offerUsable || !productUsable || !variantUsable || !companyUsable)
        {
            blocking = ErrorCodes.CartItemUnavailable;
            warnings.Add(Warning(blocking, item.Id));
        }
        else if (available < item.Quantity)
        {
            blocking = ErrorCodes.OutOfStock;
            warnings.Add(Warning(blocking, item.Id));
        }
        else if (item.Quantity < row.Offer.MinOrderQuantity)
        {
            blocking = ErrorCodes.MinQuantityNotMet;
            warnings.Add(Warning(blocking, item.Id));
        }
        else if (row.Offer.MaxOrderQuantity is { } max && item.Quantity > max)
        {
            blocking = ErrorCodes.MaxQuantityExceeded;
            warnings.Add(Warning(blocking, item.Id));
        }

        if (offerUsable && row.Offer.Price != item.UnitPriceSnapshot)
        {
            // Display only: checkout re-prices from the offer row (INV-23).
            warnings.Add(Warning(ErrorCodes.PriceChanged, item.Id));
        }

        var lineTotal = Math.Round(row.Offer.Price * item.Quantity, 2, MidpointRounding.AwayFromZero);

        var dto = new CartItemDto(
            item.Id,
            item.SellerOfferId,
            row.Offer.ProductId,
            row.Offer.ProductVariantId,
            row.Variant.Sku,
            row.Variant.NameAr,
            row.Variant.NameEn,
            Money(row.Offer.Price, row.Offer.CurrencyCode),
            item.Quantity,
            Money(lineTotal, row.Offer.CurrencyCode),
            row.Offer.MinOrderQuantity,
            row.Offer.MaxOrderQuantity,
            available,
            blocking is null,
            blocking);

        var group = new CartGroupDto(
            row.Company.Id,
            row.Company.Slug,
            row.Company.DisplayNameAr,
            row.Company.DisplayNameEn,
            [],
            Money(0m, row.Offer.CurrencyCode),
            true);

        return (dto, group, warnings.ToArray());
    }

    private static CartGroupDto UnknownGroup() => new(
        Guid.Empty, string.Empty, string.Empty, string.Empty, [], Money(0m, "EGP"), false);

    private static CartWarningDto Warning(string code, Guid itemId) => new(
        code,
        itemId,
        ErrorMessages.Get(code, "ar"),
        ErrorMessages.Get(code, "en"));

    private static MoneyDto Money(decimal amount, string currency) => new(
        Math.Round(amount, 2, MidpointRounding.AwayFromZero),
        currency);
}

/// <summary>`GET /cart` — the current cart, or an empty one (never `404`).</summary>
public sealed record GetCartQuery(string? GuestTokenHash) : IAnonymousRequest, IRequest<CartDto>;

public sealed class GetCartHandler(
    ICartStore carts,
    ICallerContextAccessor callers) : IRequestHandler<GetCartQuery, CartDto>
{
    public async Task<CartDto> Handle(GetCartQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller;
        CartAccess.EnsurePermission(caller, Permissions.CartRead, allowGuest: true);

        // No session and no guest token: there is no cart to read, and the contract answers an
        // empty DTO rather than `401` (nothing about another owner can be learned from it).
        if (caller is null && string.IsNullOrWhiteSpace(request.GuestTokenHash))
        {
            return CartMapping.Empty();
        }

        var cart = await CartAccess.FindAsync(carts, caller?.UserId, request.GuestTokenHash, cancellationToken);

        return cart is null ? CartMapping.Empty() : await CartMapping.LoadAsync(carts, cart, cancellationToken);
    }
}

/// <summary>`POST /cart/items` — add an offer; an existing line is merged unless `replace` is set.</summary>
public sealed record AddCartItemCommand(Guid OfferId, int Quantity, bool Replace, string? GuestTokenHash)
    : IAnonymousRequest, IRequest<CartDto>;

public sealed class AddCartItemValidator : AbstractValidator<AddCartItemCommand>
{
    public AddCartItemValidator()
    {
        RuleFor(x => x.OfferId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

public sealed class AddCartItemHandler(
    ICartStore carts,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<AddCartItemCommand, CartDto>
{
    public async Task<CartDto> Handle(AddCartItemCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var caller = callers.Caller;
        CartAccess.EnsureIdentity(caller, request.GuestTokenHash);
        CartAccess.EnsurePermission(caller, Permissions.CartWrite, allowGuest: true);

        var cart = await CartAccess.FindAsync(carts, caller?.UserId, request.GuestTokenHash, cancellationToken);

        if (cart is null)
        {
            cart = caller is not null
                ? Cart.CreateForUser(caller.UserId, now)
                : Cart.CreateForGuest(request.GuestTokenHash!, now);
            await carts.AddCartAsync(cart, cancellationToken);
        }

        cart.EnsureActive();
        cart.EnsureNotExpired(now);

        var row = (await carts.LoadOfferRowsAsync([request.OfferId], cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException();

        CartAccess.EnsurePurchasable(row);

        var line = await carts.FindItemByOfferAsync(cart.Id, request.OfferId, cancellationToken);
        var target = line is null
            ? request.Quantity
            : request.Replace ? request.Quantity : line.Quantity + request.Quantity;

        CartAccess.EnsureQuantity(row, target);

        if (line is null)
        {
            line = CartItem.Create(cart.Id, row.Offer.Id, target, row.Offer.Price, row.Offer.CurrencyCode, now);
            await carts.AddItemAsync(line, cancellationToken);
        }
        else
        {
            line.SetQuantity(target, now);
        }

        await carts.SaveChangesAsync(cancellationToken);

        return await CartMapping.LoadAsync(carts, cart, cancellationToken);
    }
}

/// <summary>`PATCH /cart/items/{id}` — set an absolute quantity; a foreign item is `404`.</summary>
public sealed record UpdateCartItemCommand(Guid ItemId, int Quantity, string? GuestTokenHash)
    : IAnonymousRequest, IRequest<CartDto>;

public sealed class UpdateCartItemValidator : AbstractValidator<UpdateCartItemCommand>
{
    public UpdateCartItemValidator() => RuleFor(x => x.Quantity).GreaterThan(0);
}

public sealed class UpdateCartItemHandler(
    ICartStore carts,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<UpdateCartItemCommand, CartDto>
{
    public async Task<CartDto> Handle(UpdateCartItemCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller;
        CartAccess.EnsureIdentity(caller, request.GuestTokenHash);
        CartAccess.EnsurePermission(caller, Permissions.CartWrite, allowGuest: true);

        var cart = await CartAccess.FindAsync(carts, caller?.UserId, request.GuestTokenHash, cancellationToken)
            ?? throw new NotFoundException();

        var item = await carts.FindItemAsync(cart.Id, request.ItemId, cancellationToken)
            ?? throw new NotFoundException();

        var row = (await carts.LoadOfferRowsAsync([item.SellerOfferId], cancellationToken)).SingleOrDefault()
            ?? throw new BusinessRuleException(ErrorCodes.CartItemUnavailable);

        CartAccess.EnsurePurchasable(row);
        CartAccess.EnsureQuantity(row, request.Quantity);

        item.SetQuantity(request.Quantity, clock.GetUtcNow());
        await carts.SaveChangesAsync(cancellationToken);

        return await CartMapping.LoadAsync(carts, cart, cancellationToken);
    }
}

/// <summary>`DELETE /cart/items/{id}` — idempotent: a missing line is already removed.</summary>
public sealed record RemoveCartItemCommand(Guid ItemId, string? GuestTokenHash) : IAnonymousRequest, IRequest<Unit>;

public sealed class RemoveCartItemHandler(
    ICartStore carts,
    ICallerContextAccessor callers) : IRequestHandler<RemoveCartItemCommand, Unit>
{
    public async Task<Unit> Handle(RemoveCartItemCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller;
        CartAccess.EnsureIdentity(caller, request.GuestTokenHash);
        CartAccess.EnsurePermission(caller, Permissions.CartWrite, allowGuest: true);

        var cart = await CartAccess.FindAsync(carts, caller?.UserId, request.GuestTokenHash, cancellationToken);

        if (cart is null)
        {
            return Unit.Value;
        }

        var item = await carts.FindItemAsync(cart.Id, request.ItemId, cancellationToken);

        if (item is null)
        {
            // Same answer as a deleted row, so ownership cannot be probed.
            return Unit.Value;
        }

        carts.RemoveItem(item);
        await carts.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}

/// <summary>`POST /cart/merge` — RACE-16: only the winner of `Active → Converted` merges.</summary>
public sealed record MergeCartCommand(string Strategy, string? GuestTokenHash)
    : IRequireAuthenticatedCaller, IRequest<CartDto>;

public sealed class MergeCartValidator : AbstractValidator<MergeCartCommand>
{
    private static readonly string[] Strategies = ["Sum", "Max", "KeepUser"];

    public MergeCartValidator()
    {
        RuleFor(x => x.Strategy)
            .Must(value => Strategies.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Unknown merge strategy.");
    }
}

public sealed class MergeCartHandler(
    ICartStore carts,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<MergeCartCommand, CartDto>
{
    public async Task<CartDto> Handle(MergeCartCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        CartAccess.EnsurePermission(caller, Permissions.CartWrite, allowGuest: false);

        var now = clock.GetUtcNow();
        var cart = await carts.FindActiveUserCartAsync(caller.UserId, cancellationToken);

        if (string.IsNullOrWhiteSpace(request.GuestTokenHash))
        {
            return cart is null
                ? CartMapping.Empty()
                : await CartMapping.LoadAsync(carts, cart, cancellationToken);
        }

        var guest = await carts.FindActiveGuestCartAsync(request.GuestTokenHash, cancellationToken);

        if (guest is null)
        {
            return cart is null
                ? CartMapping.Empty()
                : await CartMapping.LoadAsync(carts, cart, cancellationToken);
        }

        var guestItems = await carts.ListItemsAsync(guest.Id, cancellationToken);

        // The conditional transition is the guard: a second merge changes nothing.
        if (!await carts.TryMarkConvertedAsync(guest.Id, now, cancellationToken))
        {
            return cart is null
                ? CartMapping.Empty()
                : await CartMapping.LoadAsync(carts, cart, cancellationToken);
        }

        if (cart is null)
        {
            cart = Cart.CreateForUser(caller.UserId, now);
            await carts.AddCartAsync(cart, cancellationToken);
        }

        foreach (var guestItem in guestItems)
        {
            var existing = await carts.FindItemByOfferAsync(cart.Id, guestItem.SellerOfferId, cancellationToken);

            if (existing is null)
            {
                await carts.AddItemAsync(
                    CartItem.Create(
                        cart.Id,
                        guestItem.SellerOfferId,
                        guestItem.Quantity,
                        guestItem.UnitPriceSnapshot,
                        guestItem.Currency,
                        now),
                    cancellationToken);

                continue;
            }

            if (string.Equals(request.Strategy, "KeepUser", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(request.Strategy, "Max", StringComparison.OrdinalIgnoreCase))
            {
                existing.SetQuantity(Math.Max(existing.Quantity, guestItem.Quantity), now);
                continue;
            }

            existing.AddQuantity(guestItem.Quantity, now);
        }

        await carts.SaveChangesAsync(cancellationToken);

        return await CartMapping.LoadAsync(carts, cart, cancellationToken);
    }
}

/// <summary>`POST /cart/apply-coupon` — one coupon per cart, never a second one (OD-32).</summary>
public sealed record ApplyCouponCommand(string Code) : IRequireAuthenticatedCaller, IRequest<CartDto>;

public sealed class ApplyCouponValidator : AbstractValidator<ApplyCouponCommand>
{
    public ApplyCouponValidator() => RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
}

public sealed class ApplyCouponHandler(
    ICartStore carts,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<ApplyCouponCommand, CartDto>
{
    public async Task<CartDto> Handle(ApplyCouponCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        CartAccess.EnsurePermission(caller, Permissions.CartWrite, allowGuest: false);

        var cart = await carts.FindActiveUserCartAsync(caller.UserId, cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.CartEmpty);

        var items = await carts.ListItemsAsync(cart.Id, cancellationToken);

        if (items.Count == 0)
        {
            throw new BusinessRuleException(ErrorCodes.CartEmpty);
        }

        var normalized = Coupon.Normalize(request.Code);
        var applied = cart.CouponId is { } currentId
            ? await carts.FindCouponAsync(currentId, cancellationToken)
            : null;

        if (applied is not null && applied.Code != normalized)
        {
            throw new BusinessRuleException(ErrorCodes.CouponNotStackable);
        }

        var coupon = await carts.FindCouponByCodeAsync(normalized, cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.CouponInvalid);

        var redemptions = await carts.CountCouponUsagesAsync(coupon.Id, caller.UserId, cancellationToken);
        var subtotal = Math.Round(
            items.Sum(item => item.UnitPriceSnapshot * item.Quantity),
            2,
            MidpointRounding.AwayFromZero);

        coupon.ValidateFor(clock.GetUtcNow(), subtotal, redemptions);
        cart.ApplyCoupon(coupon.Id, clock.GetUtcNow());
        await carts.SaveChangesAsync(cancellationToken);

        return await CartMapping.LoadAsync(carts, cart, cancellationToken);
    }
}

/// <summary>`DELETE /cart/coupon` — idempotent; no coupon is already removed.</summary>
public sealed record RemoveCouponCommand : IRequireAuthenticatedCaller, IRequest<CartDto>;

public sealed class RemoveCouponHandler(
    ICartStore carts,
    ICallerContextAccessor callers,
    TimeProvider clock) : IRequestHandler<RemoveCouponCommand, CartDto>
{
    public async Task<CartDto> Handle(RemoveCouponCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        CartAccess.EnsurePermission(caller, Permissions.CartWrite, allowGuest: false);

        var cart = await carts.FindActiveUserCartAsync(caller.UserId, cancellationToken);

        if (cart is null)
        {
            return CartMapping.Empty();
        }

        if (cart.CouponId is not null)
        {
            cart.ClearCoupon(clock.GetUtcNow());
            await carts.SaveChangesAsync(cancellationToken);
        }

        return await CartMapping.LoadAsync(carts, cart, cancellationToken);
    }
}
