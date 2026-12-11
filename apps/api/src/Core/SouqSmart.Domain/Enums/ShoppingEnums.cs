namespace SouqSmart.Domain.Enums;

/// <summary>A cart is never deleted; it becomes `Converted`, `Abandoned` or `Expired` (INV-20/21).</summary>
public enum CartStatus
{
    Active,
    Converted,
    Abandoned,
    Expired,
}

public enum CouponStatus
{
    Active,
    Paused,
    Expired,
    Archived,
}

/// <summary>The closed OD-32 default: a simple code with percentage or fixed discount.</summary>
public enum CouponDiscountType
{
    Percentage,
    FixedAmount,
    FreeShipping,
}
