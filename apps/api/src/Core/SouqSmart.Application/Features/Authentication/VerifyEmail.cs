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

public sealed record VerifyEmailCommand(string Email, string Code, string? IpHash, string? UserAgent)
    : IAnonymousRequest, IRequest<AuthOutcome>;

public sealed class VerifyEmailValidator : AbstractValidator<VerifyEmailCommand>
{
    public VerifyEmailValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Code).NotEmpty().Length(6).Matches("^[0-9]{6}$").WithMessage("code must be 6 digits.");
    }
}

public sealed class VerifyEmailHandler(
    IIdentityStore store,
    ISessionTokenService tokens,
    IClock clock,
    ISessionPolicy policy) : IRequestHandler<VerifyEmailCommand, AuthOutcome>
{
    public async Task<AuthOutcome> Handle(VerifyEmailCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var user = await store.FindUserByEmailAsync(UserAccount.NormalizeEmail(request.Email), cancellationToken)
            ?? throw new NotFoundException();

        var token = await store.FindLatestTokenAsync(user.Id, VerificationPurpose.EmailVerification, cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);

        if (!token.IsUsable(now)
            || !string.Equals(token.CodeHash, tokens.HashVerificationCode(user.Id, request.Code), StringComparison.Ordinal))
        {
            token.RegisterFailedAttempt(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);
        }

        // One conditional UPDATE: twenty concurrent submissions of the same code give exactly
        // one verified account and one session (part 6 atomicity proof).
        if (!await store.TryConsumeVerificationTokenAsync(token.Id, now, cancellationToken))
        {
            token.RegisterFailedAttempt(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);
        }

        user.MarkEmailVerified(now);

        // A verified email is the first point at which a session may exist.
        var sessionToken = tokens.CreateSessionToken();
        var session = Session.Start(user.Id, tokens.HashSessionToken(sessionToken), RoleCodes.Customer, now,
            policy.SessionLifetime, request.IpHash, request.UserAgent);

        await store.AddSessionAsync(session, cancellationToken);

        var roles = await store.GetRoleCodesAsync(user.Id, cancellationToken);
        store.AddAudit(AuditLog.Record("EmailVerified", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);

        return new AuthOutcome(
            new AuthResultDto(
                LoginHandler.BuildIdentity(user, roles, RoleCodes.Customer),
                LoginHandler.ToDto(session),
                new AuthLinksDto(null, null, null)),
            sessionToken);
    }
}
