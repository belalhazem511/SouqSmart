using SouqSmart.Domain.Security;

namespace SouqSmart.Infrastructure.Persistence;

/// <summary>
/// System role rows. Ids are fixed so the migration is deterministic and later slices can
/// reference a role without a lookup. `Staff` is the A-9 addition.
/// </summary>
public static class RolesSeed
{
    public static readonly IReadOnlyList<(Guid Id, string Code, string NameAr, string NameEn)> Rows =
    [
        (Guid.Parse("0192f000-0000-7000-8000-000000000001"), RoleCodes.Customer, "عميل", "Customer"),
        (Guid.Parse("0192f000-0000-7000-8000-000000000002"), RoleCodes.BusinessBuyer, "مشترٍ تجاري", "Business buyer"),
        (Guid.Parse("0192f000-0000-7000-8000-000000000003"), RoleCodes.Vendor, "بائع", "Vendor"),
        (Guid.Parse("0192f000-0000-7000-8000-000000000004"), RoleCodes.Admin, "مدير", "Admin"),
        (Guid.Parse("0192f000-0000-7000-8000-000000000005"), RoleCodes.SuperAdmin, "مدير أعلى", "Super admin"),
        (Guid.Parse("0192f000-0000-7000-8000-000000000006"), RoleCodes.ServiceProvider, "مزود خدمة", "Service provider"),
        (Guid.Parse("0192f000-0000-7000-8000-000000000007"), RoleCodes.Staff, "فريق الدعم", "Staff"),
    ];

    public static Guid IdFor(string roleCode) =>
        Rows.FirstOrDefault(row => row.Code == roleCode).Id;
}
