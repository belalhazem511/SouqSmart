using System.Text.Json;
using FluentValidation;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.API.Middlewares;

/// <summary>
/// Single place that turns errors into a response. Expected business failures
/// (<see cref="AppException"/>) and validation failures become the shared envelopes;
/// anything unexpected becomes a 500 <c>SERVER_ERROR</c>.
/// </summary>
public class GlobalExceptionHandlingMiddleware(RequestDelegate next)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context, ILogger<GlobalExceptionHandlingMiddleware> logger)
    {
        var locale = ErrorMessages.ResolveLocale(
            context.Request.Headers.AcceptLanguage.FirstOrDefault()
            ?? context.Request.Headers["x-locale"].FirstOrDefault());

        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                logger.LogError(exception, "Unhandled error after the response had started");
                throw;
            }

            await WriteErrorAsync(context, exception, locale, logger);
        }
    }

    private static async Task WriteErrorAsync(
        HttpContext context,
        Exception exception,
        string locale,
        ILogger logger)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        switch (exception)
        {
            case ValidationException validation:
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;

                var response = new ValidationErrorResponse
                {
                    StatusCode = StatusCodes.Status400BadRequest,
                    Code = ErrorCodes.ValidationError,
                    ErrorMessage = ErrorMessages.Get(ErrorCodes.ValidationError, locale),
                    Errors = validation.Errors
                        .GroupBy(failure => failure.PropertyName)
                        .Select(group => new ValidationMessage
                        {
                            Field = group.Key,
                            Errors = group.Select(failure => failure.ErrorMessage),
                        }),
                };

                await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
                return;
            }

            case AppException appException:
            {
                var status = StatusByCode.TryGetValue(appException.Code, out var mapped)
                    ? mapped
                    : MapStatus(appException);
                var code = status == StatusCodes.Status500InternalServerError
                    ? ErrorCodes.ServerError
                    : appException.Code;

                context.Response.StatusCode = status;

                if (status == StatusCodes.Status500InternalServerError)
                {
                    logger.LogError(appException, "Unhandled error {Code} on {Method} {Path}",
                        code, context.Request.Method, context.Request.Path);
                }
                else
                {
                    logger.LogWarning("Handled error {Code} on {Method} {Path}",
                        code, context.Request.Method, context.Request.Path);
                }

                var response = new ErrorResponse
                {
                    StatusCode = status,
                    Code = code,
                    ErrorMessage = ErrorMessages.Get(code, locale, appException.Args),
                    Detail = appException.Detail,
                };

                await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
                return;
            }

            default:
            {
                logger.LogError(exception, "Unhandled error on {Method} {Path}",
                    context.Request.Method, context.Request.Path);

                context.Response.StatusCode = StatusCodes.Status500InternalServerError;

                var response = new ErrorResponse
                {
                    StatusCode = StatusCodes.Status500InternalServerError,
                    Code = ErrorCodes.ServerError,
                    ErrorMessage = ErrorMessages.Get(ErrorCodes.ServerError, locale),
                };

                await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
                return;
            }
        }
    }

    /// <summary>
    /// A documented business code decides its status (Phase 2 contract), so the same
    /// exception type can answer `409` on a duplicate and `400` on an expired code.
    /// </summary>
    private static readonly Dictionary<string, int> StatusByCode = new(StringComparer.Ordinal)
    {
        // Generic codes (contract §5.1): mapped explicitly so no catalog code depends on the type fallback.
        [ErrorCodes.ValidationError] = StatusCodes.Status400BadRequest,
        [ErrorCodes.BadRequest] = StatusCodes.Status400BadRequest,
        [ErrorCodes.Unauthorized] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.Forbidden] = StatusCodes.Status403Forbidden,
        [ErrorCodes.NotFound] = StatusCodes.Status404NotFound,
        [ErrorCodes.Conflict] = StatusCodes.Status409Conflict,
        [ErrorCodes.RouteNotFound] = StatusCodes.Status404NotFound,
        [ErrorCodes.ServerError] = StatusCodes.Status500InternalServerError,
        [ErrorCodes.EmailAlreadyRegistered] = StatusCodes.Status409Conflict,
        [ErrorCodes.PhoneAlreadyRegistered] = StatusCodes.Status409Conflict,
        [ErrorCodes.CodeInvalidOrExpired] = StatusCodes.Status400BadRequest,
        [ErrorCodes.InvalidCredentials] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.EmailNotVerified] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.AccountSuspended] = StatusCodes.Status403Forbidden,
        [ErrorCodes.AccountLocked] = StatusCodes.Status423Locked,
        [ErrorCodes.TwoFactorRequired] = StatusCodes.Status403Forbidden,
        [ErrorCodes.TwoFactorInvalid] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.TwoFactorAlreadyEnabled] = StatusCodes.Status409Conflict,
        [ErrorCodes.RoleSwitchNotPermitted] = StatusCodes.Status403Forbidden,
        [ErrorCodes.CsrfFailed] = StatusCodes.Status403Forbidden,
        [ErrorCodes.OAuthNotConfigured] = StatusCodes.Status400BadRequest,
        [ErrorCodes.MembershipRequired] = StatusCodes.Status403Forbidden,
        [ErrorCodes.CompanyNotActive] = StatusCodes.Status403Forbidden,
        [ErrorCodes.DocumentRequired] = StatusCodes.Status409Conflict,
        [ErrorCodes.IllegalStateTransition] = StatusCodes.Status409Conflict,
        [ErrorCodes.ApplicationAlreadySubmitted] = StatusCodes.Status409Conflict,
        // Contract §5.2 and §8: If-Match mismatch is 412, not 409.
        [ErrorCodes.ConcurrencyConflict] = StatusCodes.Status412PreconditionFailed,
        [ErrorCodes.OwnerAlreadyExists] = StatusCodes.Status409Conflict,
        [ErrorCodes.PreconditionRequired] = StatusCodes.Status428PreconditionRequired,
        [ErrorCodes.InvalidFilter] = StatusCodes.Status400BadRequest,
        [ErrorCodes.InvalidSort] = StatusCodes.Status400BadRequest,
        [ErrorCodes.InvalidCursor] = StatusCodes.Status400BadRequest,
        [ErrorCodes.ReviewRequired] = StatusCodes.Status409Conflict,
        [ErrorCodes.SkuAlreadyExists] = StatusCodes.Status409Conflict,
        [ErrorCodes.BarcodeAlreadyExists] = StatusCodes.Status409Conflict,
        [ErrorCodes.DuplicateBrand] = StatusCodes.Status409Conflict,
        [ErrorCodes.DuplicateCategory] = StatusCodes.Status409Conflict,
        [ErrorCodes.ImportValidationFailed] = StatusCodes.Status422UnprocessableEntity,
        [ErrorCodes.ProductNotPublished] = StatusCodes.Status409Conflict,
        [ErrorCodes.SellingPaused] = StatusCodes.Status403Forbidden,
        [ErrorCodes.StockCorrectionBelowReserved] = StatusCodes.Status409Conflict,
        [ErrorCodes.InsufficientStock] = StatusCodes.Status409Conflict,
        [ErrorCodes.StockAlertExists] = StatusCodes.Status409Conflict,
        [ErrorCodes.PayloadTooLarge] = StatusCodes.Status413PayloadTooLarge,
        [ErrorCodes.UnsupportedMediaType] = StatusCodes.Status415UnsupportedMediaType,
        [ErrorCodes.StorageNotConfigured] = StatusCodes.Status503ServiceUnavailable,
        [ErrorCodes.CartEmpty] = StatusCodes.Status409Conflict,
        [ErrorCodes.CartItemUnavailable] = StatusCodes.Status409Conflict,
        [ErrorCodes.MinQuantityNotMet] = StatusCodes.Status409Conflict,
        [ErrorCodes.MaxQuantityExceeded] = StatusCodes.Status409Conflict,
        [ErrorCodes.CouponInvalid] = StatusCodes.Status409Conflict,
        [ErrorCodes.CouponExpired] = StatusCodes.Status409Conflict,
        [ErrorCodes.CouponExhausted] = StatusCodes.Status409Conflict,
        [ErrorCodes.CouponNotStackable] = StatusCodes.Status409Conflict,
        [ErrorCodes.OfferNotActive] = StatusCodes.Status409Conflict,
        [ErrorCodes.OutOfStock] = StatusCodes.Status409Conflict,
        [ErrorCodes.PriceChanged] = StatusCodes.Status409Conflict,
        [ErrorCodes.CancelNotAllowed] = StatusCodes.Status409Conflict,
        [ErrorCodes.OrderAlreadyPaid] = StatusCodes.Status409Conflict,
        [ErrorCodes.PaymentMethodUnavailable] = StatusCodes.Status409Conflict,
        [ErrorCodes.ShippingUnavailable] = StatusCodes.Status409Conflict,
        [ErrorCodes.AreaNotCovered] = StatusCodes.Status409Conflict,
        [ErrorCodes.IdempotencyKeyReused] = StatusCodes.Status409Conflict,
        [ErrorCodes.IdempotencyInProgress] = StatusCodes.Status409Conflict,
        [ErrorCodes.PaymentAmountMismatch] = StatusCodes.Status409Conflict,
        [ErrorCodes.RefundExceedsCaptured] = StatusCodes.Status409Conflict,
        [ErrorCodes.WebhookSignatureInvalid] = StatusCodes.Status401Unauthorized,
        // Unknown webhook event is logged and still acknowledged with 200; a replay is also acknowledged.
        [ErrorCodes.WebhookEventUnknown] = StatusCodes.Status200OK,
        [ErrorCodes.WebhookReplay] = StatusCodes.Status200OK,
        [ErrorCodes.PdfNotAvailable] = StatusCodes.Status404NotFound,
        [ErrorCodes.SettlementPeriodExists] = StatusCodes.Status409Conflict,
        [ErrorCodes.QuotationNotDraft] = StatusCodes.Status409Conflict,
        [ErrorCodes.CompanyNotApproved] = StatusCodes.Status409Conflict,
        [ErrorCodes.OfferAlreadyAccepted] = StatusCodes.Status409Conflict,
        [ErrorCodes.OfferNotLatest] = StatusCodes.Status409Conflict,
        [ErrorCodes.OfferValidityElapsed] = StatusCodes.Status409Conflict,
        [ErrorCodes.QuotationExpired] = StatusCodes.Status409Conflict,
        [ErrorCodes.OfferAlreadyDecided] = StatusCodes.Status409Conflict,
        [ErrorCodes.QuotationPdfTokenInvalid] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.InstallationCompletionEvidenceRequired] = StatusCodes.Status409Conflict,
        [ErrorCodes.ProviderNotAvailable] = StatusCodes.Status409Conflict,
        [ErrorCodes.AppointmentSlotUnavailable] = StatusCodes.Status409Conflict,
        [ErrorCodes.FeatureDisabled] = StatusCodes.Status403Forbidden,
        [ErrorCodes.PolicyTbd] = StatusCodes.Status403Forbidden,
        [ErrorCodes.ReturnWindowClosed] = StatusCodes.Status409Conflict,
        [ErrorCodes.ReturnQuantityExceeded] = StatusCodes.Status409Conflict,
        [ErrorCodes.ReviewNotEligible] = StatusCodes.Status409Conflict,
        [ErrorCodes.ReviewAlreadySubmitted] = StatusCodes.Status409Conflict,
        [ErrorCodes.MessageTicketClosed] = StatusCodes.Status409Conflict,
        // Marking another user's notification is 404, never 403 (contracts/customer-services.md, INV-02).
        [ErrorCodes.NotificationNotOwned] = StatusCodes.Status404NotFound,
        [ErrorCodes.RateLimited] = StatusCodes.Status429TooManyRequests,
    };

    private static int MapStatus(AppException exception) => exception switch
    {
        NotFoundException => StatusCodes.Status404NotFound,
        BadRequestException => StatusCodes.Status400BadRequest,
        ConflictException => StatusCodes.Status409Conflict,
        UnAuthorizedException => StatusCodes.Status401Unauthorized,
        ForbiddenException => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status500InternalServerError,
    };
}
