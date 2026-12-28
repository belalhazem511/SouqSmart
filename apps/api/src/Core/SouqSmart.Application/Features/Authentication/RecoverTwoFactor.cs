using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Authentication;

/// <summary>
/// Sign in with a recovery code instead of the authenticator. The password is already verified
/// (the challenge exists), the code is single-use, and every session of the user is revoked
/// before the new one is issued.
/// </summary>
public sealed record RecoverTwoFactorCommand(
    Guid ChallengeId,
    string RecoveryCode,
    string? IpHash,
    string? UserAgent) : IAnonymousRequest, IRequest<AuthOutcome>;

public sealed class RecoverTwoFactorValidator : AbstractValidator<RecoverTwoFactorCommand>
{
    public RecoverTwoFactorValidator()
    {
        RuleFor(x => x.ChallengeId).NotEmpty();
        RuleFor(x => x.RecoveryCode).NotEmpty().MinimumLength(8).MaximumLength(20);
    }
}

public sealed class RecoverTwoFactorHandler(
    IIdentityStore store,
    ISessionTokenService tokens,
    IClock clock,
    ISessionPolicy policy) : IRequestHandler<RecoverTwoFactorCommand, AuthOutcome>
{
    public async Task<AuthOutcome> Handle(RecoverTwoFactorCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var challenge = await store.FindTokenByIdAsync(request.ChallengeId, cancellationToken);

        // The same answer for an unknown, used or expired challenge, and for a wrong code:
        // nothing here tells a caller whether an account exists or has codes.
        if (challenge is null
            || challenge.Purpose != VerificationPurpose.TwoFactorChallenge
            || !challenge.IsUsable(now))
        {
            throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);
        }

        var user = await store.FindUserByIdAsync(challenge.UserId, cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);

        if (!user.IsActive)
        {
            throw new BusinessRuleException(ErrorCodes.AccountSuspended);
        }

        var codeHash = RecoveryCodeGenerator.Hash(user.Id, request.RecoveryCode);

        // One conditional UPDATE decides the winner: a concurrent retry with the same code loses.
        // A code that was already used is refused, but the refusal is not counted as a failed
        // attempt on the challenge: only a code that does not verify counts, so a concurrent
        // replay cannot invalidate the challenge before the genuine request consumes it.
        if (!await store.TryConsumeRecoveryCodeAsync(user.Id, codeHash, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.TwoFactorInvalid);
        }

        // One conditional UPDATE of the challenge row decides which request may use it: a
        // recovery code and a TOTP code presented together on one challenge cannot both mint a
        // session (part 6 Step 1). The failed-attempt counter above only matches a Pending
        // challenge, so a loser never overwrites the winner's Used row.
        if (!await store.TryConsumeVerificationTokenAsync(challenge.Id, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);
        }

        // A recovered account may have a compromised session, so all of them end here.
        await store.RevokeSessionsAsync(user.Id, Session.RevokedByTwoFactorRecovery, now, cancellationToken);

        var roles = await store.GetRoleCodesAsync(user.Id, cancellationToken);
        var privilegedRole = roles.FirstOrDefault(RoleCodes.Privileged.Contains) ?? RoleCodes.Admin;

        var sessionToken = tokens.CreateSessionToken();
        var session = Session.Start(user.Id, tokens.HashSessionToken(sessionToken), privilegedRole, now,
            policy.SessionLifetime, request.IpHash, request.UserAgent);

        await store.AddSessionAsync(session, cancellationToken);
        user.RecordSuccessfulLogin(now);

        var remaining = await store.CountUnusedRecoveryCodesAsync(user.Id, cancellationToken);

        // No code, no hash and no hint about the remaining set is written to the audit log.
        store.AddAudit(AuditLog.Record("TwoFactorRecovered", nameof(UserAccount), user.Id.ToString(), now, user.Id,
            data: $"{{\"remainingCodes\":{remaining}}}"));
        await store.SaveChangesAsync(cancellationToken);

        return new AuthOutcome(
            new AuthResultDto(
                LoginHandler.BuildIdentity(user, roles, privilegedRole),
                LoginHandler.ToDto(session),
                new AuthLinksDto(null, null, null)),
            sessionToken);
    }
}
