using SouqSmart.Domain.Enums;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// One login identity. Roles are held in <see cref="UserRole"/>; <see cref="AccountType"/>
/// is onboarding intent only and must never be read as a permission.
/// </summary>
public sealed class UserAccount : AuditableEntity
{
    private UserAccount()
    {
    }

    public string Email { get; private set; } = null!;

    public string? PasswordHash { get; private set; }

    public string FirstName { get; private set; } = null!;

    public string LastName { get; private set; } = null!;

    public string? Phone { get; private set; }

    public string PreferredLanguage { get; private set; } = "ar";

    public AccountType AccountType { get; private set; }

    public DateTimeOffset? EmailVerifiedAt { get; private set; }

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset? DeactivatedAt { get; private set; }

    public bool TwoFactorEnabled { get; private set; }

    public string? TwoFactorSecretEncrypted { get; private set; }

    /// <summary>Last TOTP time step this account used. A replay of the same step is refused.</summary>
    public long? TwoFactorLastUsedStep { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutUntil { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public bool IsEmailVerified => EmailVerifiedAt is not null;

    public string DisplayName => string.IsNullOrWhiteSpace(LastName) ? FirstName : $"{FirstName} {LastName}";

    public static UserAccount Register(
        string email,
        string passwordHash,
        string firstName,
        string lastName,
        AccountType accountType,
        string preferredLanguage,
        DateTimeOffset now) => new()
        {
            Email = NormalizeEmail(email),
            PasswordHash = passwordHash,
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            AccountType = accountType,
            PreferredLanguage = preferredLanguage,
            CreatedAt = now,
        };

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public void MarkEmailVerified(DateTimeOffset now)
    {
        EmailVerifiedAt ??= now;
        MarkUpdated(now);
    }

    public void UpdateProfile(string firstName, string lastName, string? phone, string preferredLanguage, DateTimeOffset now)
    {
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        PreferredLanguage = preferredLanguage;
        MarkUpdated(now);
    }

    public void RecordSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginCount = 0;
        LockoutUntil = null;
        LastLoginAt = now;
        MarkUpdated(now);
    }

    /// <summary>Counts a failed password attempt and locks the account at the threshold.</summary>
    public void RecordFailedLogin(DateTimeOffset now, int threshold, TimeSpan lockoutDuration)
    {
        FailedLoginCount++;

        if (FailedLoginCount >= threshold)
        {
            LockoutUntil = now + lockoutDuration;
            FailedLoginCount = 0;
        }

        MarkUpdated(now);
    }

    public bool IsLockedOut(DateTimeOffset now) => LockoutUntil is not null && LockoutUntil > now;

    public void SetPassword(string passwordHash, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        MarkUpdated(now);
    }

    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        DeactivatedAt = now;
        MarkUpdated(now);
    }

    /// <summary>
    /// Stores a new secret without enabling 2FA. The account stays in the enrolment state
    /// until a code from that secret is confirmed.
    /// </summary>
    public void BeginTwoFactorEnrollment(string protectedSecret, DateTimeOffset now)
    {
        TwoFactorSecretEncrypted = protectedSecret;
        TwoFactorEnabled = false;
        TwoFactorLastUsedStep = null;
        MarkUpdated(now);
    }

    public void EnableTwoFactor(DateTimeOffset now)
    {
        TwoFactorEnabled = true;
        MarkUpdated(now);
    }

    /// <summary>
    /// Records a successful TOTP step. Returns false when the step was already used, so a
    /// code cannot be replayed inside its 30-second window.
    /// </summary>
    public bool TryConsumeTwoFactorStep(long step, DateTimeOffset now)
    {
        if (TwoFactorLastUsedStep is not null && TwoFactorLastUsedStep >= step)
        {
            return false;
        }

        TwoFactorLastUsedStep = step;
        MarkUpdated(now);
        return true;
    }

    /// <summary>Clears the second factor. Used by an operator recovery action, never by a route.</summary>
    public void ResetTwoFactor(DateTimeOffset now)
    {
        TwoFactorEnabled = false;
        TwoFactorSecretEncrypted = null;
        TwoFactorLastUsedStep = null;
        MarkUpdated(now);
    }
}
