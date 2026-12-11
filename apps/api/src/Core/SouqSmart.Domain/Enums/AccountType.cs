namespace SouqSmart.Domain.Enums;

/// <summary>
/// The onboarding intent of an account. It is **never** used for authorization;
/// roles are the only source of authority (INV-06).
/// </summary>
public enum AccountType
{
    Individual = 0,
    Business = 1,
    Vendor = 2,
}
