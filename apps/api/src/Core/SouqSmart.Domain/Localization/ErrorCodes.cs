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
}
