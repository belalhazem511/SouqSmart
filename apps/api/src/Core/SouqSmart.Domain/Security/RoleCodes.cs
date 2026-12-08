namespace SouqSmart.Domain.Security;

/// <summary>
/// System role codes. A role row is the only way to hold authority; `AccountType`
/// and any request field are never consulted (INV-06).
/// </summary>
public static class RoleCodes
{
    public const string Customer = "Customer";
    public const string BusinessBuyer = "BusinessBuyer";
    public const string Vendor = "Vendor";
    public const string Admin = "Admin";
    public const string SuperAdmin = "SuperAdmin";
    public const string ServiceProvider = "ServiceProvider";

    /// <summary>A-9: first-class role for support staff. It grants no admin capability.</summary>
    public const string Staff = "Staff";

    public static readonly IReadOnlyList<string> All =
    [
        Customer,
        BusinessBuyer,
        Vendor,
        Admin,
        SuperAdmin,
        ServiceProvider,
        Staff,
    ];

    /// <summary>Roles that may hold an elevated (2FA-gated) session.</summary>
    public static readonly IReadOnlyList<string> Privileged = [Admin, SuperAdmin];
}
