namespace SouqSmart.Domain.Enums;

/// <summary>The §11 company application states. `SellingPaused` is a flag, never a state (A-2).</summary>
public enum CompanyStatus
{
    Draft,
    PendingReview,
    ChangesRequested,
    Approved,
    Rejected,
    Suspended,
    Archived,
}

public enum CompanyDocumentType
{
    CommercialRegister,
    TaxCard,
    NationalId,
    VendorAgreement,
    BankLetter,
    Other,
}

public enum CompanyDocumentStatus
{
    Pending,
    Verified,
    Rejected,
    Expired,
}

public enum CompanyMembershipRole
{
    Owner,
    Manager,
    Staff,
}

public enum CompanyMembershipStatus
{
    Invited,
    Active,
    Suspended,
    Removed,
}

public enum ServiceKind
{
    Shipping,
    Installation,
    Both,
}

public enum CompanyBadgeType
{
    Verified,
    Premium,
    TopRated,
    FastShipper,
    AuthorizedInstaller,
}

public enum ApprovalReviewStatus
{
    Pending,
    Approved,
    Rejected,
    Superseded,
}

/// <summary>Closed set, so rejection reporting can aggregate (contracts/admin.md).</summary>
public enum CompanyRejectionReason
{
    DocumentsInvalid,
    DocumentsMissing,
    IneligibleCategory,
    Duplicate,
    PolicyViolation,
    Other,
}

public enum CompanyStatusAction
{
    Suspend,
    Reinstate,
    Archive,
}
