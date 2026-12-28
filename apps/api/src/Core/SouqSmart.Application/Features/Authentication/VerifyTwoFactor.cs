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

public sealed record VerifyTwoFactorCommand(
    Guid ChallengeId,
    string Code,
    string? IpHash,
    string? UserAgent) : IAnonymousRequest, IRequest<AuthOutcome>;

public sealed class VerifyTwoFactorValidator : AbstractValidator<VerifyTwoFactorCommand>
{
    public VerifyTwoFactorValidator()
    {
        RuleFor(x => x.ChallengeId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().Length(6).Matches("^[0-9]{6}$");
    }
}

public sealed class VerifyTwoFactorHandler(
    IIdentityStore store,
    ITotpService totp,
    ISecretProtector protector,
    ISessionTokenService tokens,
    IClock clock,
    ISessionPolicy policy) : IRequestHandler<VerifyTwoFactorCommand, AuthOutcome>
{
    public async Task<AuthOutcome> Handle(VerifyTwoFactorCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var challenge = await store.FindTokenByIdAsync(request.ChallengeId, cancellationToken);

        // An unknown, expired or used challenge is the same answer: the id is opaque.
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

        if (user.TwoFactorSecretEncrypted is null
            || !totp.TryVerify(protector.Unprotect(user.TwoFactorSecretEncrypted), request.Code, now, out var step))
        {
            await store.RegisterFailedTokenAttemptAsync(challenge.Id, now, cancellationToken);
            throw new BusinessRuleException(ErrorCodes.TwoFactorInvalid);
        }

        // A TOTP code is accepted once per time step, so a second login with the same code
        // inside its 30-second window fails instead of minting another session. The consumed
        // step is the step of the MATCHED code, not the clock step: with the clock step, a code
        // used just before a boundary was accepted again just after it (found by the part 5 soak).
        // The guard is ONE conditional UPDATE of the account row, so twenty concurrent
        // verifications of one code give exactly one success (part 6 atomicity proof).
        // A valid code that loses the step race is refused, but it is NOT a failed attempt: the
        // attempt counter protects against wrong codes, and counting concurrent replays on the
        // shared challenge could invalidate the challenge before the genuine request consumes it
        // (found by the Step 4 soak). Two concurrent replays therefore never burn the challenge.
        if (!await store.TryConsumeTwoFactorStepAsync(user.Id, step, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.TwoFactorInvalid);
        }

        // The challenge is the second single-use gate, and it is also ONE conditional UPDATE:
        // two different valid credentials (the code of the current step and the code of the
        // previous step, both inside the +-1 window) presented together share one challenge, so
        // only the first may mint a session. A read-then-write consume let both win (part 6
        // Step 1). The credential is consumed before the challenge on purpose: a wrong code
        // never burns the login challenge.
        if (!await store.TryConsumeVerificationTokenAsync(challenge.Id, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);
        }

        var roles = await store.GetRoleCodesAsync(user.Id, cancellationToken);
        var privilegedRole = roles.FirstOrDefault(RoleCodes.Privileged.Contains) ?? RoleCodes.Admin;

        var sessionToken = tokens.CreateSessionToken();
        var session = Session.Start(user.Id, tokens.HashSessionToken(sessionToken), privilegedRole, now,
            policy.SessionLifetime, request.IpHash, request.UserAgent);

        await store.AddSessionAsync(session, cancellationToken);
        user.RecordSuccessfulLogin(now);
        store.AddAudit(AuditLog.Record("TwoFactorVerified", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);

        return new AuthOutcome(
            new AuthResultDto(
                LoginHandler.BuildIdentity(user, roles, privilegedRole),
                LoginHandler.ToDto(session),
                new AuthLinksDto(null, null, null)),
            sessionToken);
    }
}
