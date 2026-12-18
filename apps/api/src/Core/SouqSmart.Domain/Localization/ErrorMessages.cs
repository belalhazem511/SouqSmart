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
            [ErrorCodes.MembershipRequired] = "You are not an active member of a company.",
            [ErrorCodes.CompanyNotActive] = "The company is not active.",
            [ErrorCodes.DocumentRequired] = "A required document is missing.",
            [ErrorCodes.IllegalStateTransition] = "The company is not in a state that allows this action.",
            [ErrorCodes.ApplicationAlreadySubmitted] = "The application is already submitted.",
            [ErrorCodes.ConcurrencyConflict] = "Another change was saved first. Reload and try again.",
            [ErrorCodes.PreconditionRequired] = "This request needs an If-Match header.",
            [ErrorCodes.OwnerAlreadyExists] = "That user already owns a company.",
            [ErrorCodes.InvalidFilter] = "A filter value is not valid.",
            [ErrorCodes.InvalidSort] = "A sort value is not valid.",
            [ErrorCodes.InvalidCursor] = "The cursor is not valid for this filter and sort.",
            [ErrorCodes.StorageNotConfigured] = "File storage is not configured on this server.",
            [ErrorCodes.PayloadTooLarge] = "The file is larger than the limit for its purpose.",
            [ErrorCodes.UnsupportedMediaType] = "The file type is not allowed for its purpose.",
            [ErrorCodes.ReviewRequired] = "This change needs an approved review before it can be published.",
            [ErrorCodes.SkuAlreadyExists] = "This SKU already exists.",
            [ErrorCodes.BarcodeAlreadyExists] = "This barcode already exists.",
            [ErrorCodes.DuplicateBrand] = "A brand with this name already exists.",
            [ErrorCodes.DuplicateCategory] = "A category with this name already exists.",
            [ErrorCodes.ImportValidationFailed] = "The import file is not valid.",
            [ErrorCodes.ProductNotPublished] = "This product is not published, so it cannot be offered.",
            [ErrorCodes.SellingPaused] = "Selling is paused for this company.",
            [ErrorCodes.StockCorrectionBelowReserved] = "The stock cannot go below the reserved quantity.",
            [ErrorCodes.InsufficientStock] = "There is not enough stock for this request.",
            [ErrorCodes.StockAlertExists] = "You already asked to be notified for this offer.",
            [ErrorCodes.CartEmpty] = "The cart is empty.",
            [ErrorCodes.CartItemUnavailable] = "An item in the cart cannot be bought right now.",
            [ErrorCodes.MinQuantityNotMet] = "The quantity is below this offer's minimum.",
            [ErrorCodes.MaxQuantityExceeded] = "The quantity is above this offer's maximum.",
            [ErrorCodes.CouponInvalid] = "The coupon code is not valid for this cart.",
            [ErrorCodes.CouponExpired] = "The coupon code has expired.",
            [ErrorCodes.CouponExhausted] = "The coupon code has reached its limit.",
            [ErrorCodes.CouponNotStackable] = "Only one coupon can be used per cart.",
            [ErrorCodes.OfferNotActive] = "This offer is not available for purchase.",
            [ErrorCodes.OutOfStock] = "There is not enough stock for this quantity.",
            [ErrorCodes.PriceChanged] = "The price of this offer changed; review the new price.",
            [ErrorCodes.CancelNotAllowed] = "This order cannot be cancelled in its current state.",
            [ErrorCodes.OrderAlreadyPaid] = "This order has already been paid.",
            [ErrorCodes.PaymentMethodUnavailable] = "This payment method is not available.",
            [ErrorCodes.ShippingUnavailable] = "Shipping is not available for this cart.",
            [ErrorCodes.AreaNotCovered] = "No shipping rate covers this area.",
            [ErrorCodes.IdempotencyKeyReused] = "The same idempotency key was used with a different request.",
            [ErrorCodes.IdempotencyInProgress] = "A request with this idempotency key is still running.",
            [ErrorCodes.PaymentAmountMismatch] = "The declared amount does not match the amount due.",
            [ErrorCodes.RefundExceedsCaptured] = "The refund is larger than the captured amount that is left.",
            [ErrorCodes.WebhookSignatureInvalid] = "The payment notification could not be verified.",
            [ErrorCodes.WebhookEventUnknown] = "The payment notification is not recognised.",
            [ErrorCodes.WebhookReplay] = "The payment notification was already processed.",
            [ErrorCodes.PdfNotAvailable] = "The document is not generated yet.",
            [ErrorCodes.SettlementPeriodExists] = "A settlement for this company and period already exists.",
            [ErrorCodes.QuotationNotDraft] = "Only a draft quotation can be changed or submitted.",
            [ErrorCodes.CompanyNotApproved] = "A selected company is not approved.",
            [ErrorCodes.OfferAlreadyAccepted] = "Another offer for this quotation was already accepted.",
            [ErrorCodes.OfferNotLatest] = "A newer version of this offer exists. Reload and review it first.",
            [ErrorCodes.OfferValidityElapsed] = "This offer has expired.",
            [ErrorCodes.QuotationExpired] = "This quotation request has expired.",
            [ErrorCodes.OfferAlreadyDecided] = "This offer is no longer editable.",
            [ErrorCodes.QuotationPdfTokenInvalid] = "The download link is not valid or has expired.",
            [ErrorCodes.InstallationCompletionEvidenceRequired] = "Provider completion evidence is required before confirmation.",
            [ErrorCodes.ProviderNotAvailable] = "No approved provider is available for this area.",
            [ErrorCodes.AppointmentSlotUnavailable] = "The requested appointment window is not available.",
            [ErrorCodes.FeatureDisabled] = "This feature is not enabled.",
            [ErrorCodes.PolicyTbd] = "This policy has not been approved yet.",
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
            [ErrorCodes.MembershipRequired] = "أنت لست عضواً نشطاً في شركة.",
            [ErrorCodes.CompanyNotActive] = "الشركة غير نشطة.",
            [ErrorCodes.DocumentRequired] = "مستند مطلوب غير موجود.",
            [ErrorCodes.IllegalStateTransition] = "الشركة ليست في حالة تسمح بهذا الإجراء.",
            [ErrorCodes.ApplicationAlreadySubmitted] = "الطلب مُقدَّم بالفعل.",
            [ErrorCodes.ConcurrencyConflict] = "تم حفظ تغيير آخر أولاً. أعد التحميل ثم حاول.",
            [ErrorCodes.PreconditionRequired] = "هذا الطلب يحتاج ترويسة If-Match.",
            [ErrorCodes.OwnerAlreadyExists] = "هذا المستخدم يملك شركة بالفعل.",
            [ErrorCodes.InvalidFilter] = "قيمة ترشيح غير صحيحة.",
            [ErrorCodes.InvalidSort] = "قيمة ترتيب غير صحيحة.",
            [ErrorCodes.InvalidCursor] = "مؤشر الصفحة غير صحيح لهذا الترشيح والترتيب.",
            [ErrorCodes.StorageNotConfigured] = "تخزين الملفات غير مهيأ على هذا الخادم.",
            [ErrorCodes.PayloadTooLarge] = "الملف أكبر من الحد المسموح لهذا الغرض.",
            [ErrorCodes.UnsupportedMediaType] = "نوع الملف غير مسموح لهذا الغرض.",
            [ErrorCodes.ReviewRequired] = "يحتاج هذا التغيير إلى مراجعة معتمدة قبل النشر.",
            [ErrorCodes.SkuAlreadyExists] = "رمز SKU هذا موجود بالفعل.",
            [ErrorCodes.BarcodeAlreadyExists] = "الباركود هذا موجود بالفعل.",
            [ErrorCodes.DuplicateBrand] = "توجد علامة تجارية بهذا الاسم.",
            [ErrorCodes.DuplicateCategory] = "يوجد تصنيف بهذا الاسم.",
            [ErrorCodes.ImportValidationFailed] = "ملف الاستيراد غير صالح.",
            [ErrorCodes.ProductNotPublished] = "هذا المنتج غير منشور، لذلك لا يمكن عرضه.",
            [ErrorCodes.SellingPaused] = "البيع متوقف لهذه الشركة.",
            [ErrorCodes.StockCorrectionBelowReserved] = "لا يمكن أن يقل المخزون عن الكمية المحجوزة.",
            [ErrorCodes.InsufficientStock] = "لا يوجد مخزون كافٍ لهذا الطلب.",
            [ErrorCodes.StockAlertExists] = "سبق أن طلبت التنبيه لهذا العرض.",
            [ErrorCodes.CartEmpty] = "السلة فارغة.",
            [ErrorCodes.CartItemUnavailable] = "عنصر في السلة غير متاح للشراء حالياً.",
            [ErrorCodes.MinQuantityNotMet] = "الكمية أقل من الحد الأدنى لهذا العرض.",
            [ErrorCodes.MaxQuantityExceeded] = "الكمية تتجاوز الحد الأقصى لهذا العرض.",
            [ErrorCodes.CouponInvalid] = "كود الخصم غير صالح لهذه السلة.",
            [ErrorCodes.CouponExpired] = "انتهت صلاحية كود الخصم.",
            [ErrorCodes.CouponExhausted] = "وصل كود الخصم إلى حده الأقصى.",
            [ErrorCodes.CouponNotStackable] = "يمكن استخدام كود خصم واحد فقط لكل سلة.",
            [ErrorCodes.OfferNotActive] = "هذا العرض غير متاح للشراء.",
            [ErrorCodes.OutOfStock] = "لا يوجد مخزون كافٍ لهذه الكمية.",
            [ErrorCodes.PriceChanged] = "تغير سعر هذا العرض؛ راجع السعر الجديد.",
            [ErrorCodes.CancelNotAllowed] = "لا يمكن إلغاء هذا الطلب في حالته الحالية.",
            [ErrorCodes.OrderAlreadyPaid] = "هذا الطلب مدفوع بالفعل.",
            [ErrorCodes.PaymentMethodUnavailable] = "طريقة الدفع هذه غير متاحة.",
            [ErrorCodes.ShippingUnavailable] = "الشحن غير متاح لهذه السلة.",
            [ErrorCodes.AreaNotCovered] = "لا توجد تعرفة شحن تغطي هذه المنطقة.",
            [ErrorCodes.IdempotencyKeyReused] = "استُخدم نفس مفتاح الطلب مع طلب مختلف.",
            [ErrorCodes.IdempotencyInProgress] = "لا يزال طلب بنفس مفتاح الطلب قيد التنفيذ.",
            [ErrorCodes.PaymentAmountMismatch] = "المبلغ المُصرَّح به لا يطابق المبلغ المستحق.",
            [ErrorCodes.RefundExceedsCaptured] = "المبلغ المسترد أكبر من المبلغ المحصَّل المتبقي.",
            [ErrorCodes.WebhookSignatureInvalid] = "تعذر التحقق من إشعار الدفع.",
            [ErrorCodes.WebhookEventUnknown] = "إشعار الدفع غير معروف.",
            [ErrorCodes.WebhookReplay] = "تمت معالجة إشعار الدفع مسبقاً.",
            [ErrorCodes.PdfNotAvailable] = "المستند لم يتم إصداره بعد.",
            [ErrorCodes.SettlementPeriodExists] = "توجد تسوية لهذه الشركة عن هذه الفترة بالفعل.",
            [ErrorCodes.QuotationNotDraft] = "لا يمكن تغيير أو إرسال طلب عروض الأسعار إلا في حالة المسودة.",
            [ErrorCodes.CompanyNotApproved] = "إحدى الشركات المختارة غير معتمدة.",
            [ErrorCodes.OfferAlreadyAccepted] = "تم قبول عرض آخر لهذا الطلب بالفعل.",
            [ErrorCodes.OfferNotLatest] = "يوجد إصدار أحدث من هذا العرض. أعد التحميل وراجعه أولاً.",
            [ErrorCodes.OfferValidityElapsed] = "انتهت صلاحية هذا العرض.",
            [ErrorCodes.QuotationExpired] = "انتهت صلاحية طلب عروض الأسعار.",
            [ErrorCodes.OfferAlreadyDecided] = "لم يعد هذا العرض قابلاً للتعديل.",
            [ErrorCodes.QuotationPdfTokenInvalid] = "رابط التحميل غير صالح أو منتهي الصلاحية.",
            [ErrorCodes.InstallationCompletionEvidenceRequired] = "يجب إرفاق دليل إتمام التركيب من مقدم الخدمة قبل التأكيد.",
            [ErrorCodes.ProviderNotAvailable] = "لا يوجد مقدم خدمة معتمد متاح لهذه المنطقة.",
            [ErrorCodes.AppointmentSlotUnavailable] = "الموعد المطلوب غير متاح.",
            [ErrorCodes.FeatureDisabled] = "هذه الميزة غير مفعلة.",
            [ErrorCodes.PolicyTbd] = "لم يتم اعتماد هذه السياسة بعد.",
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
