namespace SouqSmart.Domain.Localization;

public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string RouteNotFound = "ROUTE_NOT_FOUND";
    public const string ServerError = "SERVER_ERROR";
    public const string BadRequest = "BAD_REQUEST";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";

    // Authentication and account (S1). Codes enter this list only with the slice that raises them.
    public const string CodeInvalidOrExpired = "CODE_INVALID_OR_EXPIRED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string EmailAlreadyRegistered = "EMAIL_ALREADY_REGISTERED";
    public const string PhoneAlreadyRegistered = "PHONE_ALREADY_REGISTERED";
    public const string EmailNotVerified = "EMAIL_NOT_VERIFIED";
    public const string AccountSuspended = "ACCOUNT_SUSPENDED";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string TwoFactorRequired = "TWO_FACTOR_REQUIRED";
    public const string TwoFactorInvalid = "TWO_FACTOR_INVALID";
    public const string TwoFactorAlreadyEnabled = "TWO_FACTOR_ALREADY_ENABLED";
    public const string RoleSwitchNotPermitted = "ROLE_SWITCH_NOT_PERMITTED";
    public const string CsrfFailed = "CSRF_FAILED";
    public const string OAuthNotConfigured = "OAUTH_NOT_CONFIGURED";
    public const string RateLimited = "RATE_LIMITED";

    // Companies and vendor onboarding (S2). Codes enter this list only with the slice that raises them.
    public const string MembershipRequired = "MEMBERSHIP_REQUIRED";
    public const string CompanyNotActive = "COMPANY_NOT_ACTIVE";
    public const string DocumentRequired = "DOCUMENT_REQUIRED";
    public const string IllegalStateTransition = "ILLEGAL_STATE_TRANSITION";
    public const string ApplicationAlreadySubmitted = "APPLICATION_ALREADY_SUBMITTED";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string PreconditionRequired = "PRECONDITION_REQUIRED";
    public const string OwnerAlreadyExists = "OWNER_ALREADY_EXISTS";
    public const string InvalidFilter = "INVALID_FILTER";
    public const string InvalidSort = "INVALID_SORT";
    public const string StorageNotConfigured = "STORAGE_NOT_CONFIGURED";
    public const string PayloadTooLarge = "PAYLOAD_TOO_LARGE";
    public const string UnsupportedMediaType = "UNSUPPORTED_MEDIA_TYPE";

    // Catalog browse (S3).
    public const string InvalidCursor = "INVALID_CURSOR";

    // Catalog governance (S4).
    public const string ReviewRequired = "REVIEW_REQUIRED";
    public const string SkuAlreadyExists = "SKU_ALREADY_EXISTS";
    public const string BarcodeAlreadyExists = "BARCODE_ALREADY_EXISTS";
    public const string DuplicateBrand = "DUPLICATE_BRAND";
    public const string DuplicateCategory = "DUPLICATE_CATEGORY";
    public const string ImportValidationFailed = "IMPORT_VALIDATION_FAILED";

    /// <summary>Price and stock arrive with offers (S5); refusing them beats dropping them silently.</summary>

    /// <summary>An offer may only target a published product (INV-15).</summary>
    public const string ProductNotPublished = "PRODUCT_NOT_PUBLISHED";

    /// <summary>The company flag `SellingPaused` blocks offer publishing and stock edits (A-2).</summary>
    public const string SellingPaused = "SELLING_PAUSED";

    /// <summary>A stock correction that would end below the reserved quantity (RACE-11).</summary>
    public const string StockCorrectionBelowReserved = "STOCK_CORRECTION_BELOW_RESERVED";

    /// <summary>Not enough free stock for the requested reservation or purchase.</summary>
    public const string InsufficientStock = "INSUFFICIENT_STOCK";

    /// <summary>The caller already watches this offer with the same contact.</summary>
    public const string StockAlertExists = "STOCK_ALERT_EXISTS";

    // Shopping (S6): cart, wishlist and coupon application. Redemption caps are enforced at checkout.
    public const string CartEmpty = "CART_EMPTY";
    public const string CartItemUnavailable = "CART_ITEM_UNAVAILABLE";
    public const string MinQuantityNotMet = "MIN_QUANTITY_NOT_MET";
    public const string MaxQuantityExceeded = "MAX_QUANTITY_EXCEEDED";
    public const string CouponInvalid = "COUPON_INVALID";
    public const string CouponExpired = "COUPON_EXPIRED";
    public const string CouponExhausted = "COUPON_EXHAUSTED";
    public const string CouponNotStackable = "COUPON_NOT_STACKABLE";
    public const string OfferNotActive = "OFFER_NOT_ACTIVE";
    public const string PriceChanged = "PRICE_CHANGED";
    public const string OutOfStock = "OUT_OF_STOCK";

    // Checkout, orders and fulfilment (S7).
    public const string CancelNotAllowed = "CANCEL_NOT_ALLOWED";
    public const string OrderAlreadyPaid = "ORDER_ALREADY_PAID";
    public const string PaymentMethodUnavailable = "PAYMENT_METHOD_UNAVAILABLE";
    public const string ShippingUnavailable = "SHIPPING_UNAVAILABLE";
    public const string AreaNotCovered = "AREA_NOT_COVERED";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
    public const string IdempotencyInProgress = "IDEMPOTENCY_IN_PROGRESS";
    public const string PaymentAmountMismatch = "PAYMENT_AMOUNT_MISMATCH";

    // Payments, finance and settlements (S8).
    public const string RefundExceedsCaptured = "REFUND_EXCEEDS_CAPTURED";
    public const string WebhookSignatureInvalid = "WEBHOOK_SIGNATURE_INVALID";
    public const string WebhookEventUnknown = "WEBHOOK_EVENT_UNKNOWN";
    public const string WebhookReplay = "WEBHOOK_REPLAY";
    public const string PdfNotAvailable = "PDF_NOT_AVAILABLE";
    public const string SettlementPeriodExists = "SETTLEMENT_PERIOD_EXISTS";

    // Quotations (S9). Codes enter this list only with the slice that raises them.
    public const string QuotationNotDraft = "QUOTATION_NOT_DRAFT";
    public const string CompanyNotApproved = "COMPANY_NOT_APPROVED";
    public const string OfferAlreadyAccepted = "OFFER_ALREADY_ACCEPTED";
    public const string OfferNotLatest = "OFFER_NOT_LATEST";
    public const string OfferValidityElapsed = "OFFER_VALIDITY_ELAPSED";
    public const string QuotationExpired = "QUOTATION_EXPIRED";
    public const string OfferAlreadyDecided = "OFFER_ALREADY_DECIDED";
    public const string QuotationPdfTokenInvalid = "QUOTATION_PDF_TOKEN_INVALID";

    // Installation and consultation (S10).
    public const string InstallationCompletionEvidenceRequired = "INSTALLATION_COMPLETION_EVIDENCE_REQUIRED";
    public const string ProviderNotAvailable = "PROVIDER_NOT_AVAILABLE";
    public const string AppointmentSlotUnavailable = "APPOINTMENT_SLOT_UNAVAILABLE";
    public const string FeatureDisabled = "FEATURE_DISABLED";
    public const string PolicyTbd = "POLICY_TBD";

    // After-sales, reviews and support (S11).
    public const string ReturnWindowClosed = "RETURN_WINDOW_CLOSED";
    public const string ReturnQuantityExceeded = "RETURN_QUANTITY_EXCEEDED";
    public const string ReviewNotEligible = "REVIEW_NOT_ELIGIBLE";
    public const string ReviewAlreadySubmitted = "REVIEW_ALREADY_SUBMITTED";
    public const string MessageTicketClosed = "MESSAGE_TICKET_CLOSED";
    public const string NotificationNotOwned = "NOTIFICATION_NOT_OWNED";
}
