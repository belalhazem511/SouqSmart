namespace SouqSmart.Tests.S11;

/// <summary>
/// The frozen gap baseline of the PERSISTENCE AUDIT (S11 part 5). A route in this list has no
/// real-PostgreSQL read-back test yet. The list may only SHRINK: to cover a route, point the
/// registry row at its test AND delete the key here in the same commit. The meta-test fails when a
/// registry gap is not in this list, when this list is longer than <see cref="Maximum"/>, or when
/// a key in this list is not a gap in the registry.
/// </summary>
internal static class PersistenceReadbackFrozenGaps
{
    /// <summary>The frozen maximum number of gaps. It never increases.</summary>
    public const int Maximum = 66;

    public static readonly IReadOnlySet<string> Keys = new HashSet<string>(StringComparer.Ordinal)
    {
        "DELETE api/v1/account/addresses/{id:guid}",
        "DELETE api/v1/cart/coupon",
        "DELETE api/v1/cart/items/{itemId:guid}",
        "DELETE api/v1/wishlist/items/{itemId:guid}",
        "PATCH api/v1/account/addresses/{id:guid}",
        "PATCH api/v1/account/profile",
        "PATCH api/v1/admin/companies/{id:guid}/status",
        "PATCH api/v1/cart/items/{itemId:guid}",
        "PATCH api/v1/notifications/{id:guid}/read",
        "PATCH api/v1/quotations/{id:guid}",
        "PATCH api/v1/vendor/inventory/{inventoryId:guid}",
        "PATCH api/v1/vendor/offers/{offerId:guid}",
        "PATCH api/v1/vendor/profile",
        "PATCH api/v1/vendor/quotation-offers/{id:guid}",
        "PATCH api/v1/vendor/selling-status",
        "POST api/v1/account/addresses",
        "POST api/v1/account/deactivate",
        "POST api/v1/account/switch-role",
        "POST api/v1/admin/companies",
        "POST api/v1/admin/installations/{id:guid}/assign",
        "POST api/v1/admin/payments/{id:guid}/confirm",
        "POST api/v1/admin/quotations/{id:guid}/assign",
        "POST api/v1/admin/settlements",
        "POST api/v1/auth/forgot-password",
        "POST api/v1/auth/google",
        "POST api/v1/auth/login",
        "POST api/v1/auth/logout",
        "POST api/v1/auth/recover-2fa",
        "POST api/v1/auth/register",
        "POST api/v1/auth/resend-code",
        "POST api/v1/auth/reset-password",
        "POST api/v1/auth/verify-2fa",
        "POST api/v1/auth/verify-email",
        "POST api/v1/cart/apply-coupon",
        "POST api/v1/cart/merge",
        "POST api/v1/checkout/shipping-options",
        "POST api/v1/checkout/validate",
        "POST api/v1/compatibility/check",
        "POST api/v1/consultations",
        "POST api/v1/files/uploads",
        "POST api/v1/files/uploads/{id:guid}/complete",
        "POST api/v1/installations",
        "POST api/v1/installations/{id:guid}/confirm",
        "POST api/v1/installations/{id:guid}/reschedule",
        "POST api/v1/payments",
        "POST api/v1/payments/{id:guid}/retry",
        "POST api/v1/payments/{id:guid}/transfer-proof",
        "POST api/v1/products/{productId:guid}/stock-alerts",
        "POST api/v1/products/compare",
        "POST api/v1/provider/installations/{id:guid}/complete",
        "POST api/v1/provider/installations/{id:guid}/fail",
        "POST api/v1/provider/installations/{id:guid}/start",
        "POST api/v1/quotations",
        "POST api/v1/quotations/{id:guid}/accept-offer",
        "POST api/v1/quotations/{id:guid}/cancel",
        "POST api/v1/quotations/{id:guid}/compare",
        "POST api/v1/quotations/{id:guid}/submit",
        "POST api/v1/vendor/application",
        "POST api/v1/vendor/application/reopen",
        "POST api/v1/vendor/documents",
        "POST api/v1/vendor/offers/{offerId:guid}/archive",
        "POST api/v1/vendor/products",
        "POST api/v1/vendor/products/{productId:guid}/offers",
        "POST api/v1/vendor/quotation-offers",
        "POST api/v1/webhooks/payments/{provider}",
        "POST api/v1/wishlist/items",
    };
}
