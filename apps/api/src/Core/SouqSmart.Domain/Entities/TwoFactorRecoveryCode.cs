namespace SouqSmart.Domain.Entities;

/// <summary>
/// One single-use second-factor recovery code. Only the hash is stored; the plaintext is
/// shown once when 2FA is enabled and can never be read again.
/// </summary>
public sealed class TwoFactorRecoveryCode
{
    private TwoFactorRecoveryCode()
    {
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid UserId { get; private set; }

    public string CodeHash { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public bool IsUnused => ConsumedAt is null;

    public static TwoFactorRecoveryCode Issue(Guid userId, string codeHash, DateTimeOffset now) => new()
    {
        UserId = userId,
        CodeHash = codeHash,
        CreatedAt = now,
    };
}
