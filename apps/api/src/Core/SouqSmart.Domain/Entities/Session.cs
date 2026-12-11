namespace SouqSmart.Domain.Entities;

/// <summary>
/// Server-side session. Only a hash of the cookie secret is stored (ADR-04), so a
/// database leak cannot be replayed as a credential.
/// </summary>
public sealed class Session : AuditableEntity
{
    public const string RevokedByLogout = "Logout";
    public const string RevokedByPasswordReset = "PasswordReset";
    public const string RevokedByDeactivation = "Deactivation";
    public const string RevokedByUser = "RevokedByUser";
    public const string RevokedByTwoFactorEnrolment = "TwoFactorEnrolled";

    public const string RevokedByTwoFactorRecovery = "TwoFactorRecovered";

    /// <summary>
    /// Active role of a session issued to a privileged account that has not enrolled a
    /// second factor. Such a session carries no roles and no permissions: the only calls it
    /// can make are the two enrolment routes (INV-05 stays intact).
    /// </summary>
    public const string TwoFactorSetupRole = "TwoFactorSetup";

    private Session()
    {
    }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = null!;

    public string ActiveRole { get; private set; } = null!;

    /// <summary>
    /// Vendor mode only (A-6): the company this session acts for, chosen by
    /// `POST /account/switch-role` from an active membership. Re-validated on every request.
    /// </summary>
    public Guid? ActiveCompanyId { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? LastSeenAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokedReason { get; private set; }

    public string? IpHash { get; private set; }

    public string? UserAgent { get; private set; }

    public UserAccount User { get; private set; } = null!;

    public static Session Start(
        Guid userId,
        string tokenHash,
        string activeRole,
        DateTimeOffset now,
        TimeSpan lifetime,
        string? ipHash,
        string? userAgent) => new()
    {
        UserId = userId,
        TokenHash = tokenHash,
        ActiveRole = activeRole,
        CreatedAt = now,
        LastSeenAt = now,
        ExpiresAt = now + lifetime,
        IpHash = ipHash,
        UserAgent = Truncate(userAgent, 500),
    };

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTimeOffset now, string reason)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokedReason = reason;
        MarkUpdated(now);
    }

    /// <summary>Changes the acting role. Authorization still re-checks the role each request (INV-06).</summary>
    public void SwitchActiveRole(string role, DateTimeOffset now)
    {
        ActiveRole = role;
        MarkUpdated(now);
    }

    /// <summary>
    /// Enters vendor mode for one company. The caller has already proved an active membership;
    /// switching to customer mode clears the context again.
    /// </summary>
    public void SetActiveCompany(Guid? companyId, DateTimeOffset now)
    {
        ActiveCompanyId = companyId;
        MarkUpdated(now);
    }

    public void RecordSeen(DateTimeOffset now)
    {
        LastSeenAt = now;
        MarkUpdated(now);
    }

    private static string? Truncate(string? value, int length) =>
        value is null || value.Length <= length ? value : value[..length];
}
