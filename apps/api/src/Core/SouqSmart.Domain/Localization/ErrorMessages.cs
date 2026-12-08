using System.Globalization;

namespace SouqSmart.Domain.Localization;

public static class ErrorMessages
{
    private const string EnglishLocale = "en";
    private const string ArabicLocale = "ar";

    private static readonly Dictionary<string, Dictionary<string, string>> Messages = new()
    {
        [EnglishLocale] = new()
        {
            [ErrorCodes.ValidationError] = "One or more fields are invalid.",
            [ErrorCodes.RouteNotFound] = "The requested route was not found.",
            [ErrorCodes.ServerError] = "An unexpected server error occurred.",
            [ErrorCodes.BadRequest] = "The request is not valid.",
            [ErrorCodes.NotFound] = "The requested resource was not found.",
            [ErrorCodes.Conflict] = "The request conflicts with the current state.",
            [ErrorCodes.Unauthorized] = "Authentication is required.",
            [ErrorCodes.Forbidden] = "You are not allowed to perform this action.",
            [ErrorCodes.CodeInvalidOrExpired] = "The code is invalid or has expired.",
            [ErrorCodes.InvalidCredentials] = "The email or password is incorrect.",
            [ErrorCodes.EmailAlreadyRegistered] = "This email is already registered.",
            [ErrorCodes.PhoneAlreadyRegistered] = "This phone number is already registered.",
            [ErrorCodes.EmailNotVerified] = "Verify your email before signing in.",
            [ErrorCodes.AccountSuspended] = "This account is suspended.",
            [ErrorCodes.AccountLocked] = "Too many failed attempts. Try again later.",
            [ErrorCodes.TwoFactorRequired] = "A second factor is required to sign in.",
            [ErrorCodes.TwoFactorInvalid] = "The second factor code is not valid.",
            [ErrorCodes.TwoFactorAlreadyEnabled] = "The second factor is already enabled.",
            [ErrorCodes.RoleSwitchNotPermitted] = "You cannot switch to this role.",
            [ErrorCodes.CsrfFailed] = "The request could not be verified. Reload the page and try again.",
            [ErrorCodes.OAuthNotConfigured] = "Google sign-in is not available yet.",
            [ErrorCodes.RateLimited] = "Too many requests. Try again later.",
        },
        [ArabicLocale] = new()
        {
            [ErrorCodes.ValidationError] = "فشل التحقق من صحة البيانات المدخلة.",
            [ErrorCodes.RouteNotFound] = "المسار المطلوب غير موجود.",
            [ErrorCodes.ServerError] = "حدث خطأ غير متوقع في الخادم.",
            [ErrorCodes.BadRequest] = "الطلب غير صالح.",
            [ErrorCodes.NotFound] = "العنصر المطلوب غير موجود.",
            [ErrorCodes.Conflict] = "يوجد تعارض مع البيانات الحالية.",
            [ErrorCodes.Unauthorized] = "المصادقة مطلوبة.",
            [ErrorCodes.Forbidden] = "لا تملك صلاحية لتنفيذ هذا الإجراء.",
            [ErrorCodes.CodeInvalidOrExpired] = "الرمز غير صالح أو انتهت صلاحيته.",
            [ErrorCodes.InvalidCredentials] = "البريد الإلكتروني أو كلمة المرور غير صحيحة.",
            [ErrorCodes.EmailAlreadyRegistered] = "هذا البريد الإلكتروني مسجل بالفعل.",
            [ErrorCodes.PhoneAlreadyRegistered] = "رقم الهاتف هذا مسجل بالفعل.",
            [ErrorCodes.EmailNotVerified] = "أكد بريدك الإلكتروني قبل تسجيل الدخول.",
            [ErrorCodes.AccountSuspended] = "تم إيقاف هذا الحساب.",
            [ErrorCodes.AccountLocked] = "محاولات كثيرة فاشلة. حاول مرة أخرى لاحقاً.",
            [ErrorCodes.TwoFactorRequired] = "يلزم عامل تحقق ثانٍ لتسجيل الدخول.",
            [ErrorCodes.TwoFactorInvalid] = "رمز العامل الثاني غير صحيح.",
            [ErrorCodes.TwoFactorAlreadyEnabled] = "العامل الثاني مفعّل بالفعل.",
            [ErrorCodes.RoleSwitchNotPermitted] = "لا يمكنك التحويل إلى هذا الدور.",
            [ErrorCodes.CsrfFailed] = "تعذر التحقق من الطلب. أعد تحميل الصفحة وحاول مرة أخرى.",
            [ErrorCodes.OAuthNotConfigured] = "تسجيل الدخول عبر جوجل غير متاح حالياً.",
            [ErrorCodes.RateLimited] = "عدد الطلبات كبير. حاول مرة أخرى لاحقاً.",
        },
    };

    public static string ResolveLocale(string? acceptLanguageHeader)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguageHeader))
        {
            return EnglishLocale;
        }

        var primary = acceptLanguageHeader
            .Split(',')[0]
            .Split(';')[0]
            .Trim()
            .Split('-')[0]
            .ToLowerInvariant();

        return primary == ArabicLocale ? ArabicLocale : EnglishLocale;
    }

    public static string Get(string code, string locale, params object?[] args)
    {
        var dictionary = Messages.TryGetValue(locale, out var localized) ? localized : Messages[EnglishLocale];
        var template = dictionary.TryGetValue(code, out var message) ? message : code;

        return args.Length == 0
            ? template
            : string.Format(CultureInfo.InvariantCulture, template, args);
    }
}
