using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// One short-lived code (email verification, password reset, 2FA challenge).
/// Only the hash is stored; a code can be consumed once and only while
/// <see cref="VerificationTokenStatus.Pending"/>.
/// </summary>
public sealed class VerificationToken : AuditableEntity
{
    public const int MaxAttempts = 5;

    private VerificationToken()
    {
    }

    public Guid UserId { get; private set; }

    public VerificationPurpose Purpose { get; private set; }

    public string CodeHash { get; private set; } = null!;

    public VerificationTokenStatus Status { get; private set; } = VerificationTokenStatus.Pending;

    public int AttemptCount { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public static VerificationToken Issue(
        Guid userId,
        VerificationPurpose purpose,
        string codeHash,
        DateTimeOffset now,
        TimeSpan lifetime) => new()
    {
        UserId = userId,
        Purpose = purpose,
        CodeHash = codeHash,
        CreatedAt = now,
        ExpiresAt = now + lifetime,
    };

    public bool IsUsable(DateTimeOffset now) =>
        Status == VerificationTokenStatus.Pending && ExpiresAt > now;

    /// <summary>Consumes the token, or throws when it is no longer usable.</summary>
    public void Consume(DateTimeOffset now)
    {
        if (!IsUsable(now))
        {
            throw new BadRequestException(SouqSmart.Domain.Localization.ErrorCodes.CodeInvalidOrExpired);
        }

        Status = VerificationTokenStatus.Used;
        ConsumedAt = now;
        MarkUpdated(now);
    }

    /// <summary>Counts a wrong code. The fifth failure invalidates the token.</summary>
    public void RegisterFailedAttempt(DateTimeOffset now)
    {
        AttemptCount++;

        if (AttemptCount >= MaxAttempts)
        {
            Status = VerificationTokenStatus.Invalidated;
        }

        MarkUpdated(now);
    }

    public void Supersede(DateTimeOffset now)
    {
        if (Status != VerificationTokenStatus.Pending)
        {
            return;
        }

        Status = VerificationTokenStatus.Superseded;
        MarkUpdated(now);
    }
}
