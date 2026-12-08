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

    /// <summary>Declared for S2 (`GET /admin/companies`); no S1 route requires it.</summary>
    public const string AdminCompaniesReview = "admin.companies.review";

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
        AdminCompaniesReview,
        StaffSupportQueue,
    ];

    private static readonly string[] CustomerPermissions =
    [
        ProfileRead,
        ProfileWrite,
        AddressRead,
        AddressWrite,
        NotificationRead,
        AccountDeactivate,
        AccountSwitchCustomer,
    ];

    private static readonly string[] StaffPermissions =
    [
        ProfileRead,
        ProfileWrite,
        AddressRead,
        AddressWrite,
        NotificationRead,
        StaffSupportQueue,
    ];

    private static readonly string[] VendorPermissions =
    [
        .. CustomerPermissions,
        AccountSwitchVendor,
    ];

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
                case RoleCodes.ServiceProvider:
                    result.UnionWith(CustomerPermissions);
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
