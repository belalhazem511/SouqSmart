namespace SouqSmart.Domain.Security;

/// <summary>
/// The closed permission catalogue for the current contract. A permission is a
/// capability token returned by `GET /auth/me` for UI gating; every route still
/// re-checks it server-side (ADR-09).
/// </summary>
public static class Permissions
{
    public const string ProfileRead = "profile.read";
    public const string ProfileWrite = "profile.write";
    public const string AddressRead = "address.read";
    public const string AddressWrite = "address.write";
    public const string NotificationRead = "notification.read";
    public const string AccountDeactivate = "account.deactivate";
    public const string AccountSwitchCustomer = "account.switch.customer";
    public const string AccountSwitchVendor = "account.switch.vendor";

    // S6 — the buyer cart and wishlist. A guest cart is reached by its cookie, not by a permission.
    public const string CartRead = "cart.read";
    public const string CartWrite = "cart.write";
    public const string OrderRead = "order.read";
    public const string OrderWrite = "order.write";
    public const string WishlistRead = "wishlist.read";
    public const string WishlistWrite = "wishlist.write";

    /// <summary>Declared for S2 (`GET /admin/companies`); no S1 route requires it.</summary>
    public const string AdminCompaniesReview = "admin.companies.review";

    /// <summary>S2: create a company on a vendor's behalf (never approve it).</summary>
    public const string AdminCompaniesWrite = "admin.companies.write";

    /// <summary>S2: suspend, reinstate or archive a company.</summary>
    public const string AdminCompaniesManage = "admin.companies.manage";

    /// <summary>S2: read the caller's own company application and documents (vendor mode).</summary>
    public const string VendorProfileRead = "vendor.profile.read";

    /// <summary>S2: change the caller's own company profile (owner or manager).</summary>
    public const string VendorProfileWrite = "vendor.profile.write";

    /// <summary>S2: upload company documents (owner or manager).</summary>
    public const string VendorDocumentSubmit = "vendor.document.submit";

    /// <summary>S2: submit or reopen the company application (owner only).</summary>
    public const string VendorApplicationSubmit = "vendor.application.submit";

    /// <summary>S2: declare and read file assets the caller owns.</summary>
    /// <summary>S4: read the caller's own product submissions (company context only).</summary>
    public const string VendorCatalogRead = "vendor.catalog.read";

    /// <summary>S4: submit and change products, import rows and brand/category requests.</summary>
    public const string VendorCatalogWrite = "vendor.catalog.write";

    /// <summary>S4: the admin product review queue and the approve/reject decisions.</summary>
    public const string AdminProductsReview = "admin.products.review";

    /// <summary>S4: the brand/category request queues and their decisions.</summary>
    public const string AdminCatalogManage = "admin.catalog.manage";

    // S8 — payments and finance. A vendor reads only its own ledger projection.
    public const string PaymentRead = "payment.read";
    public const string PaymentWrite = "payment.write";
    public const string VendorFinanceRead = "vendor.finance.read";
    public const string AdminFinanceRead = "admin.finance.read";
    public const string AdminFinanceWrite = "admin.finance.write";

    // S9 — quotations. Customer side: own requests; vendor side: assigned requests and own offers.
    public const string QuotationRead = "quotation.read";
    public const string QuotationWrite = "quotation.write";
    public const string VendorQuotationRead = "vendor.quotation.read";
    public const string VendorQuotationWrite = "vendor.quotation.write";
    public const string AdminQuotationsManage = "admin.quotations.manage";

    // S11 — after-sales, reviews and support.
    public const string ReturnRead = "return.read";
    public const string ReturnWrite = "return.write";
    public const string WarrantyRead = "warranty.read";
    public const string ReviewWrite = "review.write";
    public const string SupportRead = "support.read";
    public const string SupportWrite = "support.write";
    public const string ConversationRead = "conversation.read";
    public const string ConversationWrite = "conversation.write";
    public const string VendorReturnRead = "vendor.return.read";
    public const string AdminReturnsRead = "admin.returns.read";
    public const string AdminReturnsManage = "admin.returns.manage";
    public const string AdminReviewsModerate = "admin.reviews.moderate";

    // S10 — installations and consultations.
    public const string InstallationRead = "installation.read";
    public const string InstallationWrite = "installation.write";
    public const string ProviderInstallationRead = "provider.installation.read";
    public const string ProviderInstallationWrite = "provider.installation.write";
    public const string ConsultationRead = "consultation.read";
    public const string ConsultationWrite = "consultation.write";
    public const string AdminInstallationsRead = "admin.installations.read";
    public const string AdminInstallationsManage = "admin.installations.manage";

    public const string FileUpload = "file.upload";

    public const string FileRead = "file.read";

    /// <summary>Declared for S11 (support queue); no S1 route requires it.</summary>
    public const string StaffSupportQueue = "staff.support.queue";

    public static readonly IReadOnlyList<string> All =
    [
        ProfileRead,
        ProfileWrite,
        AddressRead,
        AddressWrite,
        NotificationRead,
        AccountDeactivate,
        AccountSwitchCustomer,
        AccountSwitchVendor,
        CartRead,
        CartWrite,
        OrderRead,
        OrderWrite,
        WishlistRead,
        WishlistWrite,
        AdminCompaniesReview,
        AdminCompaniesWrite,
        AdminCompaniesManage,
        VendorProfileRead,
        VendorProfileWrite,
        VendorDocumentSubmit,
        VendorApplicationSubmit,
        VendorCatalogRead,
        VendorCatalogWrite,
        AdminProductsReview,
        AdminCatalogManage,
        PaymentRead,
        PaymentWrite,
        VendorFinanceRead,
        AdminFinanceRead,
        AdminFinanceWrite,
        QuotationRead,
        QuotationWrite,
        VendorQuotationRead,
        VendorQuotationWrite,
        AdminQuotationsManage,
        InstallationRead,
        InstallationWrite,
        ProviderInstallationRead,
        ProviderInstallationWrite,
        ConsultationRead,
        ConsultationWrite,
        AdminInstallationsRead,
        AdminInstallationsManage,
        FileUpload,
        FileRead,
        StaffSupportQueue,
        ReturnRead,
        ReturnWrite,
        WarrantyRead,
        ReviewWrite,
        SupportRead,
        SupportWrite,
        ConversationRead,
        ConversationWrite,
        VendorReturnRead,
        AdminReturnsRead,
        AdminReturnsManage,
        AdminReviewsModerate,
    ];

    /// <summary>Declared for S8; held by Admin and Super Admin only through <see cref="All"/>.</summary>

    private static readonly string[] CustomerPermissions =
    [
        ProfileRead,
        ProfileWrite,
        AddressRead,
        AddressWrite,
        NotificationRead,
        AccountDeactivate,
        AccountSwitchCustomer,
        CartRead,
        CartWrite,
        OrderRead,
        OrderWrite,
        WishlistRead,
        WishlistWrite,
        PaymentRead,
        PaymentWrite,
        QuotationRead,
        QuotationWrite,
        InstallationRead,
        InstallationWrite,
        ConsultationRead,
        ConsultationWrite,
        ReturnRead,
        ReturnWrite,
        WarrantyRead,
        ReviewWrite,
        SupportRead,
        SupportWrite,
        ConversationRead,
        ConversationWrite,
    ];

    private static readonly string[] StaffPermissions =
    [
        ProfileRead,
        ProfileWrite,
        AddressRead,
        AddressWrite,
        NotificationRead,
        FileUpload,
        FileRead,
        StaffSupportQueue,
        SupportRead,
        SupportWrite,
        ConversationRead,
        ConversationWrite,
    ];

    /// <summary>
    /// Added on top of <see cref="VendorPermissions"/> only while the session holds a valid
    /// company context, so a vendor id in a body can never supply it.
    /// </summary>
    private static readonly string[] CompanyContextPermissions =
    [
        VendorProfileRead,
        VendorProfileWrite,
        VendorDocumentSubmit,
        VendorApplicationSubmit,
        VendorCatalogRead,
        VendorCatalogWrite,
        VendorFinanceRead,
        VendorQuotationRead,
        VendorQuotationWrite,
        VendorReturnRead,
    ];

    private static readonly string[] VendorPermissions =
    [
        .. CustomerPermissions,
        AccountSwitchVendor,
        FileUpload,
        FileRead,
    ];

    private static readonly string[] CustomerOnlyExtras =
    [
        FileUpload,
        FileRead,
    ];

    /// <summary>Capabilities that exist only inside a validated company context.</summary>
    public static IReadOnlyCollection<string> ForCompanyContext() => CompanyContextPermissions;

    /// <summary>
    /// Effective permissions for a set of role codes. Unknown codes contribute nothing.
    /// Admin and Super Admin hold the whole catalogue; Staff holds only its own subset
    /// and never inherits admin capabilities (A-9).
    /// </summary>
    public static IReadOnlyCollection<string> ForRoles(IEnumerable<string> roleCodes)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);

        foreach (var code in roleCodes)
        {
            switch (code)
            {
                case RoleCodes.Customer:
                case RoleCodes.BusinessBuyer:
                    result.UnionWith(CustomerPermissions);
                    result.UnionWith(CustomerOnlyExtras);
                    break;
                case RoleCodes.ServiceProvider:
                    result.UnionWith(CustomerPermissions);
                    result.UnionWith(CustomerOnlyExtras);
                    result.Add(ProviderInstallationRead);
                    result.Add(ProviderInstallationWrite);
                    break;
                case RoleCodes.Vendor:
                    result.UnionWith(VendorPermissions);
                    break;
                case RoleCodes.Staff:
                    result.UnionWith(StaffPermissions);
                    break;
                case RoleCodes.Admin:
                case RoleCodes.SuperAdmin:
                    result.UnionWith(All);
                    break;
                default:
                    break;
            }
        }

        return result.OrderBy(permission => permission, StringComparer.Ordinal).ToArray();
    }
}
