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

public sealed record LoginCommand(
    string Email,
    string Password,
    string? RequestedMode,
    string? IpHash,
    string? UserAgent) : IAnonymousRequest, IRequest<AuthOutcome>;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
        RuleFor(x => x.RequestedMode).Must(value => value is null or "Customer" or "Vendor")
            .WithMessage("requestedMode must be Customer or Vendor.");
    }
}

public sealed class LoginHandler(
    IIdentityStore store,
    IPasswordHasher passwordHasher,
    ISessionTokenService tokens,
    IClock clock,
    ISessionPolicy policy) : IRequestHandler<LoginCommand, AuthOutcome>
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan TwoFactorChallengeLifetime = TimeSpan.FromMinutes(5);

    public async Task<AuthOutcome> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var email = UserAccount.NormalizeEmail(request.Email);
        var user = await store.FindUserByEmailAsync(email, cancellationToken);

        // An unknown email and a wrong password return the same answer (no enumeration).
        if (user is null)
        {
            throw new BusinessRuleException(ErrorCodes.InvalidCredentials);
        }

        if (user.IsLockedOut(now))
        {
            throw new BusinessRuleException(ErrorCodes.AccountLocked);
        }

        if (user.PasswordHash is null || !passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            user.RecordFailedLogin(now, MaxFailedAttempts, LockoutDuration);
            await store.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException(ErrorCodes.InvalidCredentials);
        }

        if (!user.IsActive)
        {
            throw new BusinessRuleException(ErrorCodes.AccountSuspended);
        }

        if (!user.IsEmailVerified)
        {
            throw new BusinessRuleException(ErrorCodes.EmailNotVerified);
        }

        var roles = await store.GetRoleCodesAsync(user.Id, cancellationToken);
        var privileged = roles.Any(RoleCodes.Privileged.Contains);

        if (privileged)
        {
            if (!user.TwoFactorEnabled || user.TwoFactorSecretEncrypted is null)
            {
                // INV-05: no privileged session without a second factor. Enrolment is PA-08.
                throw new ForbiddenException();
            }

            var challenge = VerificationToken.Issue(
                user.Id,
                VerificationPurpose.TwoFactorChallenge,
                tokens.HashVerificationCode(user.Id, user.Id.ToString("N")),
                now,
                TwoFactorChallengeLifetime);

            await store.SupersedeTokensAsync(user.Id, VerificationPurpose.TwoFactorChallenge, now, cancellationToken);
            await store.AddTokenAsync(challenge, cancellationToken);
            user.RecordSuccessfulLogin(now);
            store.AddAudit(AuditLog.Record("TwoFactorChallenged", nameof(UserAccount), user.Id.ToString(), now, user.Id));
            await store.SaveChangesAsync(cancellationToken);

            var identity = BuildIdentity(user, roles, "Customer");
            return new AuthOutcome(
                new AuthResultDto(identity, null, new AuthLinksDto(null, TwoFactorRequired: true, challenge.Id)),
                null);
        }

        if (request.RequestedMode == "Vendor")
        {
            // Vendor mode needs a company context, which arrives in S2 (A-6).
            throw new BusinessRuleException(ErrorCodes.RoleSwitchNotPermitted);
        }

        var token = tokens.CreateSessionToken();
        var session = Session.Start(user.Id, tokens.HashSessionToken(token), RoleCodes.Customer, now,
            policy.SessionLifetime, request.IpHash, request.UserAgent);

        await store.AddSessionAsync(session, cancellationToken);
        user.RecordSuccessfulLogin(now);
        store.AddAudit(AuditLog.Record("LoggedIn", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);

        return new AuthOutcome(
            new AuthResultDto(BuildIdentity(user, roles, RoleCodes.Customer), ToDto(session), new AuthLinksDto(null, null, null)),
            token);
    }

    internal static IdentityDto BuildIdentity(UserAccount user, IReadOnlyCollection<string> roles, string activeRole) =>
        new(
            user.Id,
            user.Email,
            user.DisplayName,
            roles,
            activeRole,
            user.AccountType.ToString(),
            user.PreferredLanguage,
            user.IsEmailVerified,
            user.TwoFactorEnabled,
            Permissions.ForRoles(roles));

    internal static SessionDto ToDto(Session session) =>
        new(session.Id, session.CreatedAt, session.ExpiresAt, session.ActiveRole);
}
