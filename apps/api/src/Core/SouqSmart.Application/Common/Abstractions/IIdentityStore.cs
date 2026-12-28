using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>
/// Persistence port for the identity cluster (accounts, roles, sessions, one-time tokens).
/// One method per use-case need, so handlers never see EF Core.
/// </summary>
public interface IIdentityStore
{
    Task<UserAccount?> FindUserByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<UserAccount?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<bool> PhoneExistsAsync(string phone, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<string>> GetRoleCodesAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Grants a role if the user does not hold it yet. Idempotent; used when an operator gives a
    /// user a company, because company permission depends on the `Vendor` role as well.
    /// </summary>
    Task EnsureRoleAsync(Guid userId, string roleCode, DateTimeOffset now, CancellationToken cancellationToken);

    Task<CustomerProfile?> FindCustomerProfileAsync(Guid userId, CancellationToken cancellationToken);

    Task<BusinessProfile?> FindBusinessProfileAsync(Guid userId, CancellationToken cancellationToken);

    Task AddUserAsync(UserAccount user, IReadOnlyCollection<string> roleCodes, CancellationToken cancellationToken);

    Task AddCustomerProfileAsync(CustomerProfile profile, CancellationToken cancellationToken);

    Task AddBusinessProfileAsync(BusinessProfile profile, CancellationToken cancellationToken);

    Task<Session?> FindSessionByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<Session?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<VerificationToken?> FindTokenByIdAsync(Guid tokenId, CancellationToken cancellationToken);

    Task AddSessionAsync(Session session, CancellationToken cancellationToken);

    /// <summary>Revokes every active session of a user and returns how many were affected.</summary>
    Task<int> RevokeSessionsAsync(Guid userId, string reason, DateTimeOffset now, CancellationToken cancellationToken);

    Task<VerificationToken?> FindLatestTokenAsync(
        Guid userId,
        VerificationPurpose purpose,
        CancellationToken cancellationToken);

    Task AddTokenAsync(VerificationToken token, CancellationToken cancellationToken);

    /// <summary>Marks every pending token of the purpose as superseded.</summary>
    Task SupersedeTokensAsync(Guid userId, VerificationPurpose purpose, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Consumes a single-use verification token atomically with ONE conditional UPDATE: only a
    /// Pending token whose expiry is still ahead (ExpiresAt &gt; now) matches. Returns true for
    /// exactly one caller when the same code is presented concurrently, and never for a token
    /// at or after its expiry.
    /// </summary>
    Task<bool> TryConsumeVerificationTokenAsync(
        Guid tokenId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>
    /// Counts a failed code attempt with ONE conditional UPDATE that only matches a Pending
    /// token: the counter is incremented in the database (concurrent failures all count), and
    /// the fifth failure invalidates the token. A token that was already consumed (Used),
    /// superseded or invalidated is never overwritten.
    /// </summary>
    Task RegisterFailedTokenAttemptAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Deletes every recovery code of the user and issues the given hashes (rotation).</summary>
    /// <summary>
    /// Consumes a TOTP time step atomically with ONE conditional UPDATE of the account row
    /// (the stored step must be null or lower than <paramref name="step"/>). Returns true for
    /// exactly one caller when the same step is presented concurrently.
    /// </summary>
    Task<bool> TryConsumeTwoFactorStepAsync(
        Guid userId,
        long step,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task ReplaceRecoveryCodesAsync(
        Guid userId,
        IReadOnlyCollection<string> codeHashes,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>
    /// Consumes one unused code atomically. Returns true for exactly one caller when the same
    /// code is presented concurrently.
    /// </summary>
    Task<bool> TryConsumeRecoveryCodeAsync(
        Guid userId,
        string codeHash,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<int> CountUnusedRecoveryCodesAsync(Guid userId, CancellationToken cancellationToken);

    void AddAudit(AuditLog entry);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
