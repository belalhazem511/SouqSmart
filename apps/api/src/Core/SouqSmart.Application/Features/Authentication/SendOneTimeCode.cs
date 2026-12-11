using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Features.Authentication;

/// <summary>
/// Issues a new email-verification code. Always succeeds, for an unknown or an
/// already-verified email too: this route must not tell an attacker which emails exist.
/// </summary>
public sealed record ResendVerificationCodeCommand(string Email) : IAnonymousRequest, IRequest<Unit>;

public sealed class ResendVerificationCodeValidator : AbstractValidator<ResendVerificationCodeCommand>
{
    public ResendVerificationCodeValidator() =>
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
}

public sealed class ResendVerificationCodeHandler(
    IIdentityStore store,
    ISessionTokenService tokens,
    IVerificationCodeSender codeSender,
    IClock clock) : IRequestHandler<ResendVerificationCodeCommand, Unit>
{
    public async Task<Unit> Handle(ResendVerificationCodeCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var user = await store.FindUserByEmailAsync(UserAccount.NormalizeEmail(request.Email), cancellationToken);

        if (user is null || !user.IsActive || user.IsEmailVerified)
        {
            return Unit.Value;
        }

        var code = tokens.CreateVerificationCode();
        await store.SupersedeTokensAsync(user.Id, VerificationPurpose.EmailVerification, now, cancellationToken);
        await store.AddTokenAsync(
            VerificationToken.Issue(
                user.Id,
                VerificationPurpose.EmailVerification,
                tokens.HashVerificationCode(user.Id, code),
                now,
                TimeSpan.FromHours(24)),
            cancellationToken);

        store.AddAudit(AuditLog.Record("VerificationCodeResent", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);
        await codeSender.SendAsync(user.Email, code, VerificationPurpose.EmailVerification, cancellationToken);

        return Unit.Value;
    }
}

/// <summary>Starts password recovery. Always succeeds, for the same reason.</summary>
public sealed record ForgotPasswordCommand(string Email) : IAnonymousRequest, IRequest<Unit>;

public sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator() =>
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
}

public sealed class ForgotPasswordHandler(
    IIdentityStore store,
    ISessionTokenService tokens,
    IVerificationCodeSender codeSender,
    IClock clock) : IRequestHandler<ForgotPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var user = await store.FindUserByEmailAsync(UserAccount.NormalizeEmail(request.Email), cancellationToken);

        if (user is null || !user.IsActive)
        {
            return Unit.Value;
        }

        var code = tokens.CreateVerificationCode();
        await store.SupersedeTokensAsync(user.Id, VerificationPurpose.PasswordReset, now, cancellationToken);
        await store.AddTokenAsync(
            VerificationToken.Issue(
                user.Id,
                VerificationPurpose.PasswordReset,
                tokens.HashVerificationCode(user.Id, code),
                now,
                TimeSpan.FromMinutes(30)),
            cancellationToken);

        store.AddAudit(AuditLog.Record("PasswordResetRequested", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);
        await codeSender.SendAsync(user.Email, code, VerificationPurpose.PasswordReset, cancellationToken);

        return Unit.Value;
    }
}
