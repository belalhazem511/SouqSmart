using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A coupon is a code plus its limits and its order-level discount (OD-32 default: one code,
/// percentage or fixed, no stacking). Cart-time validation here is advisory; the authoritative
/// redemption check (RACE-08) runs inside checkout, in S7.
/// <para>
/// The discount rule columns belong to `Promotion` in the domain document; `promotions` is an S12
/// table, so S6 carries the rule on the coupon and the columns move in S12. Recorded as a planned
/// divergence, never an invented rate: an operator must configure a coupon before one exists.
/// </para>
/// </summary>
public sealed class Coupon : AuditableEntity
{
    private Coupon()
    {
    }

    public string Code { get; private set; } = null!;

    public CouponStatus Status { get; private set; } = CouponStatus.Active;

    public CouponDiscountType DiscountType { get; private set; }

    public decimal DiscountValue { get; private set; }

    public decimal? MaxDiscountAmount { get; private set; }

    public decimal MinOrderAmount { get; private set; }

    public int RedeemedCount { get; private set; }

    public int? MaxRedemptions { get; private set; }

    public int? MaxPerUser { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public static Coupon Create(
        string code,
        CouponDiscountType discountType,
        decimal discountValue,
        decimal? maxDiscountAmount,
        decimal minOrderAmount,
        int? maxRedemptions,
        int? maxPerUser,
        DateTimeOffset? expiresAt,
        DateTimeOffset now,
        CouponStatus status = CouponStatus.Active)
    {
        var normalized = Normalize(code);

        if (normalized.Length is 0 or > 40
            || discountValue < 0
            || (discountType == CouponDiscountType.Percentage && discountValue > 100)
            || maxDiscountAmount < 0
            || minOrderAmount < 0
            || maxRedemptions < 0
            || maxPerUser < 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new Coupon
        {
            Code = normalized,
            DiscountType = discountType,
            DiscountValue = discountValue,
            MaxDiscountAmount = maxDiscountAmount,
            MinOrderAmount = minOrderAmount,
            MaxRedemptions = maxRedemptions,
            MaxPerUser = maxPerUser,
            ExpiresAt = expiresAt,
            Status = status,
            CreatedAt = now,
        };
    }

    public static string Normalize(string code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>
    /// The cart-time check. It never consumes a redemption: `RedeemedCount` moves only at order
    /// placement (S7, RACE-08). A failed check throws the contract code, never a silent zero.
    /// </summary>
    public decimal ValidateFor(DateTimeOffset now, decimal subtotal, int redemptionsByUser)
    {
        if (Status is CouponStatus.Archived or CouponStatus.Paused or CouponStatus.Expired)
        {
            throw new BusinessRuleException(ErrorCodes.CouponInvalid);
        }

        if (ExpiresAt is { } expiresAt && expiresAt <= now)
        {
            throw new BusinessRuleException(ErrorCodes.CouponExpired);
        }

        if (MaxRedemptions is { } max && RedeemedCount >= max)
        {
            throw new BusinessRuleException(ErrorCodes.CouponExhausted);
        }

        if (MaxPerUser is { } perUser && redemptionsByUser >= perUser)
        {
            throw new BusinessRuleException(ErrorCodes.CouponExhausted);
        }

        if (subtotal < MinOrderAmount)
        {
            throw new BusinessRuleException(ErrorCodes.CouponInvalid);
        }

        return ComputeDiscount(subtotal);
    }

    /// <summary>Rounded to the money scale, never above the subtotal (INV-30 line rounding).</summary>
    public decimal ComputeDiscount(decimal subtotal)
    {
        if (subtotal <= 0)
        {
            return 0m;
        }

        var discount = DiscountType switch
        {
            CouponDiscountType.Percentage => subtotal * DiscountValue / 100m,
            CouponDiscountType.FixedAmount => DiscountValue,
            _ => 0m,
        };

        if (MaxDiscountAmount is { } cap && discount > cap)
        {
            discount = cap;
        }

        if (discount > subtotal)
        {
            discount = subtotal;
        }

        return Math.Round(discount, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>
/// Append-only redemption row; unique `(coupon_id, order_id)` is the idempotency guard (RACE-08).
/// The order foreign key arrives with the `orders` table in S7.
/// </summary>
public sealed class CouponUsage : AuditableEntity
{
    private CouponUsage()
    {
    }

    public Guid CouponId { get; private set; }

    public Guid UserAccountId { get; private set; }

    public Guid OrderId { get; private set; }

    public decimal DiscountAmount { get; private set; }

    public DateTimeOffset UsedAt { get; private set; }

    public static CouponUsage Create(
        Guid couponId,
        Guid userAccountId,
        Guid orderId,
        decimal discountAmount,
        DateTimeOffset now)
    {
        if (discountAmount < 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new CouponUsage
        {
            CouponId = couponId,
            UserAccountId = userAccountId,
            OrderId = orderId,
            DiscountAmount = discountAmount,
            UsedAt = now,
            CreatedAt = now,
        };
    }
}
