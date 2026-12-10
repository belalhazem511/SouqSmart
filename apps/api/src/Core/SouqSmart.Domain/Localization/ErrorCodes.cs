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
    public const string OffersNotAvailable = "OFFERS_NOT_AVAILABLE";
}
