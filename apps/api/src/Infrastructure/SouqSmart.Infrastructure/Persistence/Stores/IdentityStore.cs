using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>EF Core implementation of the identity port. Transactions follow the request scope.</summary>
public sealed class IdentityStore(SouqSmartDbContext db) : IIdentityStore
{
    public Task<UserAccount?> FindUserByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.UserAccounts.FirstOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken);

    public Task<UserAccount?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.UserAccounts.FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.UserAccounts.AnyAsync(user => user.Email == normalizedEmail, cancellationToken);

    public Task<bool> PhoneExistsAsync(string phone, CancellationToken cancellationToken) =>
        db.UserAccounts.AnyAsync(user => user.Phone == phone, cancellationToken);

    public async Task<IReadOnlyCollection<string>> GetRoleCodesAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.UserRoles
            .Where(userRole => userRole.UserId == userId)
            .Join(db.Roles, userRole => userRole.RoleId, role => role.Id, (_, role) => role.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<CustomerProfile?> FindCustomerProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        db.CustomerProfiles.FirstOrDefaultAsync(profile => profile.UserId == userId, cancellationToken);

    public Task<BusinessProfile?> FindBusinessProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        db.BusinessProfiles
            .Join(db.CustomerProfiles, business => business.CustomerProfileId, profile => profile.Id,
                (business, profile) => new { business, profile })
            .Where(pair => pair.profile.UserId == userId)
            .Select(pair => pair.business)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddUserAsync(
        UserAccount user,
        IReadOnlyCollection<string> roleCodes,
        CancellationToken cancellationToken)
    {
        db.UserAccounts.Add(user);

        if (roleCodes.Count == 0)
        {
            return;
        }

        var roles = await db.Roles
            .Where(role => roleCodes.Contains(role.Code))
            .Select(role => new { role.Id, role.Code })
            .ToListAsync(cancellationToken);

        foreach (var role in roles)
        {
            db.UserRoles.Add(UserRole.Assign(user.Id, role.Id, user.CreatedAt));
        }
    }

    public Task AddCustomerProfileAsync(CustomerProfile profile, CancellationToken cancellationToken)
    {
        db.CustomerProfiles.Add(profile);
        return Task.CompletedTask;
    }

    public Task AddBusinessProfileAsync(BusinessProfile profile, CancellationToken cancellationToken)
    {
        db.BusinessProfiles.Add(profile);
        return Task.CompletedTask;
    }

    public Task<Session?> FindSessionByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.Sessions.FirstOrDefaultAsync(session => session.TokenHash == tokenHash, cancellationToken);

    public Task<Session?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.Sessions.FirstOrDefaultAsync(session => session.Id == sessionId, cancellationToken);

    public Task<VerificationToken?> FindTokenByIdAsync(Guid tokenId, CancellationToken cancellationToken) =>
        db.VerificationTokens.FirstOrDefaultAsync(token => token.Id == tokenId, cancellationToken);

    public Task AddSessionAsync(Session session, CancellationToken cancellationToken)
    {
        db.Sessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<int> RevokeSessionsAsync(
        Guid userId,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        db.Sessions
            .Where(session => session.UserId == userId && session.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(session => session.RevokedAt, now)
                    .SetProperty(session => session.RevokedReason, reason)
                    .SetProperty(session => session.UpdatedAt, now),
                cancellationToken);

    public Task<VerificationToken?> FindLatestTokenAsync(
        Guid userId,
        VerificationPurpose purpose,
        CancellationToken cancellationToken) =>
        db.VerificationTokens
            .Where(token => token.UserId == userId && token.Purpose == purpose)
            .OrderByDescending(token => token.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task AddTokenAsync(VerificationToken token, CancellationToken cancellationToken)
    {
        db.VerificationTokens.Add(token);
        return Task.CompletedTask;
    }

    public Task SupersedeTokensAsync(
        Guid userId,
        VerificationPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        db.VerificationTokens
            .Where(token => token.UserId == userId
                            && token.Purpose == purpose
                            && token.Status == VerificationTokenStatus.Pending)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.Status, VerificationTokenStatus.Superseded)
                    .SetProperty(token => token.UpdatedAt, now),
                cancellationToken);

    public async Task EnsureRoleAsync(
        Guid userId,
        string roleCode,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var roleId = RolesSeed.IdFor(roleCode);

        if (roleId == Guid.Empty)
        {
            throw new ArgumentOutOfRangeException(nameof(roleCode), roleCode, "Unknown role code.");
        }

        var exists = await db.UserRoles.AnyAsync(
            link => link.UserId == userId && link.RoleId == roleId,
            cancellationToken);

        if (!exists)
        {
            db.UserRoles.Add(UserRole.Assign(userId, roleId, now));
        }
    }

    public async Task<bool> TryConsumeVerificationTokenAsync(
        Guid tokenId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // One conditional UPDATE decides the winner and checks the expiry in the same statement:
        // twenty concurrent submissions of one code give exactly one success, and a token at or
        // past ExpiresAt never matches.
        var affected = await db.VerificationTokens
            .Where(token => token.Id == tokenId
                            && token.Status == VerificationTokenStatus.Pending
                            && token.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.Status, VerificationTokenStatus.Used)
                    .SetProperty(token => token.ConsumedAt, now)
                    .SetProperty(token => token.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public Task RegisterFailedTokenAttemptAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.VerificationTokens
            .Where(token => token.Id == tokenId && token.Status == VerificationTokenStatus.Pending)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.AttemptCount, token => token.AttemptCount + 1)
                    .SetProperty(token => token.Status, token => token.AttemptCount + 1 >= VerificationToken.MaxAttempts
                        ? VerificationTokenStatus.Invalidated
                        : token.Status)
                    .SetProperty(token => token.UpdatedAt, now),
                cancellationToken);

    public async Task<bool> TryConsumeTwoFactorStepAsync(
        Guid userId,
        long step,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // One conditional UPDATE: two concurrent callers cannot both see affected == 1, and a
        // step equal to or earlier than the stored one never matches. The guard lives on the
        // account row, so it is per credential and never shared between users.
        var affected = await db.UserAccounts
            .Where(user => user.Id == userId
                           && (user.TwoFactorLastUsedStep == null || user.TwoFactorLastUsedStep < step))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(user => user.TwoFactorLastUsedStep, step)
                    .SetProperty(user => user.UpdatedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public async Task ReplaceRecoveryCodesAsync(
        Guid userId,
        IReadOnlyCollection<string> codeHashes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await db.TwoFactorRecoveryCodes
            .Where(code => code.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        foreach (var hash in codeHashes)
        {
            db.TwoFactorRecoveryCodes.Add(TwoFactorRecoveryCode.Issue(userId, hash, now));
        }
    }

    public async Task<bool> TryConsumeRecoveryCodeAsync(
        Guid userId,
        string codeHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // One conditional UPDATE: two concurrent callers cannot both see affected == 1.
        var affected = await db.TwoFactorRecoveryCodes
            .Where(code => code.UserId == userId && code.CodeHash == codeHash && code.ConsumedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(code => code.ConsumedAt, now),
                cancellationToken);

        return affected == 1;
    }

    public Task<int> CountUnusedRecoveryCodesAsync(Guid userId, CancellationToken cancellationToken) =>
        db.TwoFactorRecoveryCodes.CountAsync(code => code.UserId == userId && code.ConsumedAt == null, cancellationToken);

    public void AddAudit(AuditLog entry) => db.AuditLogs.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
