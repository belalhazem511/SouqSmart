using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A cart has exactly one owner: a user id **or** a guest token hash (INV-20), which the database
/// enforces with a check constraint. A guest cart never becomes an order (INV-21): it only ever
/// transitions `Active → Converted` when it is merged into the user cart.
/// </summary>
public sealed class Cart : AuditableEntity
{
    public const int DefaultLifetimeDays = 30;

    private Cart()
    {
    }

    public Guid? UserAccountId { get; private set; }

    public string? GuestTokenHash { get; private set; }

    public CartStatus Status { get; private set; } = CartStatus.Active;

    public string Currency { get; private set; } = "EGP";

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>One coupon per cart in v1 (OD-32: no stacking by default).</summary>
    public Guid? CouponId { get; private set; }

    /// <summary>`xmin` — the `ETag` value of the cart.</summary>
    public uint Version { get; private set; }

    public static Cart CreateForUser(Guid userId, DateTimeOffset now) =>
        new()
        {
            UserAccountId = userId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(DefaultLifetimeDays),
        };

    /// <summary>The hash of the httpOnly guest token; the raw token is never stored (INV-20).</summary>
    public static Cart CreateForGuest(string guestTokenHash, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(guestTokenHash))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new Cart
        {
            GuestTokenHash = guestTokenHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(DefaultLifetimeDays),
        };
    }

    public bool IsOwnedBy(Guid userId) => UserAccountId == userId;

    public bool IsOwnedByGuest(string guestTokenHash) =>
        GuestTokenHash is not null && string.Equals(GuestTokenHash, guestTokenHash, StringComparison.Ordinal);

    /// <summary>A converted or expired cart is read-only; the caller answers `409`.</summary>
    public void EnsureActive()
    {
        if (Status != CartStatus.Active)
        {
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }
    }

    public void EnsureNotExpired(DateTimeOffset now)
    {
        if (ExpiresAt <= now)
        {
            Status = CartStatus.Expired;
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }
    }

    public void ApplyCoupon(Guid couponId, DateTimeOffset now)
    {
        EnsureActive();
        CouponId = couponId;
        MarkUpdated(now);
    }

    public void ClearCoupon(DateTimeOffset now)
    {
        CouponId = null;
        MarkUpdated(now);
    }

    public void MarkConverted(DateTimeOffset now)
    {
        Status = CartStatus.Converted;
        MarkUpdated(now);
    }
}

/// <summary>
/// One line per `(cart, offer)` (INV-22). `UnitPriceSnapshot` is display-only: checkout prices the
/// order from the offer row, never from this value (INV-23).
/// </summary>
public sealed class CartItem : AuditableEntity
{
    private CartItem()
    {
    }

    public Guid CartId { get; private set; }

    public Guid SellerOfferId { get; private set; }

    public int Quantity { get; private set; }

    public decimal UnitPriceSnapshot { get; private set; }

    public string Currency { get; private set; } = "EGP";

    public DateTimeOffset AddedAt { get; private set; }

    public static CartItem Create(
        Guid cartId,
        Guid sellerOfferId,
        int quantity,
        decimal unitPriceSnapshot,
        string currency,
        DateTimeOffset now)
    {
        if (quantity <= 0 || unitPriceSnapshot < 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new CartItem
        {
            CartId = cartId,
            SellerOfferId = sellerOfferId,
            Quantity = quantity,
            UnitPriceSnapshot = unitPriceSnapshot,
            Currency = currency,
            CreatedAt = now,
            AddedAt = now,
        };
    }

    public void SetQuantity(int quantity, DateTimeOffset now)
    {
        if (quantity <= 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        Quantity = quantity;
        MarkUpdated(now);
    }

    public void AddQuantity(int extra, DateTimeOffset now)
    {
        if (extra <= 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        Quantity += extra;
        MarkUpdated(now);
    }
}

/// <summary>
/// One saved variant per user. `PriceWhenAdded` is a snapshot so a later price drop can be shown as
/// a drop instead of comparing the live price with itself.
/// </summary>
public sealed class WishlistItem : AuditableEntity
{
    private WishlistItem()
    {
    }

    public Guid UserAccountId { get; private set; }

    public Guid ProductVariantId { get; private set; }

    public decimal? PriceWhenAdded { get; private set; }

    public string Currency { get; private set; } = "EGP";

    public static WishlistItem Create(
        Guid userAccountId,
        Guid productVariantId,
        decimal? priceWhenAdded,
        string currency,
        DateTimeOffset now) =>
        new()
        {
            UserAccountId = userAccountId,
            ProductVariantId = productVariantId,
            PriceWhenAdded = priceWhenAdded,
            Currency = currency,
            CreatedAt = now,
        };

    /// <summary>Fills the snapshot for a row that was saved before an offer existed.</summary>
    public void SnapshotPrice(decimal price, DateTimeOffset now)
    {
        if (PriceWhenAdded is not null)
        {
            return;
        }

        PriceWhenAdded = price;
        MarkUpdated(now);
    }
}
