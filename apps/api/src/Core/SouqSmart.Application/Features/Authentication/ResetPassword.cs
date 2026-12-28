using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Authentication;

public sealed record ResetPasswordCommand(string Email, string Code, string NewPassword)
    : IAnonymousRequest, IRequest<Unit>;

public sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Code).NotEmpty().Length(6).Matches("^[0-9]{6}$");
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

public sealed class ResetPasswordHandler(
    IIdentityStore store,
    IPasswordHasher passwordHasher,
    ISessionTokenService tokens,
    IClock clock) : IRequestHandler<ResetPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var user = await store.FindUserByEmailAsync(UserAccount.NormalizeEmail(request.Email), cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);

        var token = await store.FindLatestTokenAsync(user.Id, VerificationPurpose.PasswordReset, cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);

        if (!token.IsUsable(now)
            || !string.Equals(token.CodeHash, tokens.HashVerificationCode(user.Id, request.Code), StringComparison.Ordinal))
        {
            token.RegisterFailedAttempt(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);
        }

        // One conditional UPDATE: twenty concurrent submissions of the same code give exactly
        // one password change (part 6 atomicity proof).
        if (!await store.TryConsumeVerificationTokenAsync(token.Id, now, cancellationToken))
        {
            token.RegisterFailedAttempt(now);
            await store.SaveChangesAsync(cancellationToken);
            throw new BusinessRuleException(ErrorCodes.CodeInvalidOrExpired);
        }

        user.SetPassword(passwordHasher.Hash(request.NewPassword), now);

        // Mandatory: a password reset ends every existing session (contract + INV-06).
        await store.RevokeSessionsAsync(user.Id, Session.RevokedByPasswordReset, now, cancellationToken);

        store.AddAudit(AuditLog.Record("PasswordReset", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
