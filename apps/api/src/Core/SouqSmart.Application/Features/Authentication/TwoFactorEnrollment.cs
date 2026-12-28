using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Authentication;

/// <summary>
/// PA-08 minimum: start enrolment for the **caller's own** account. A secret is generated,
/// stored protected, and returned exactly once. 2FA stays disabled until a code is confirmed.
/// </summary>
public sealed record StartTwoFactorSetupCommand : IRequireAuthenticatedCaller, IRequest<TwoFactorSetupDto>;

public sealed record TwoFactorSetupDto(string Secret, string OtpAuthUri);

public sealed class StartTwoFactorSetupHandler(
    IIdentityStore store,
    ITotpService totp,
    ISecretProtector protector,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<StartTwoFactorSetupCommand, TwoFactorSetupDto>
{
    public async Task<TwoFactorSetupDto> Handle(StartTwoFactorSetupCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();
        var now = clock.UtcNow;

        var user = await store.FindUserByIdAsync(caller.UserId, cancellationToken)
            ?? throw new UnAuthorizedException();

        if (user.TwoFactorEnabled)
        {
            throw new BusinessRuleException(ErrorCodes.TwoFactorAlreadyEnabled);
        }

        var secret = totp.GenerateSecret();

        user.BeginTwoFactorEnrollment(protector.Protect(secret), now);
        store.AddAudit(AuditLog.Record("TwoFactorEnrollmentStarted", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);

        var label = Uri.EscapeDataString($"SouqSmart:{user.Email}");
        var uri = $"otpauth://totp/{label}?secret={secret}&issuer=SouqSmart&algorithm=SHA1&digits=6&period=30";

        return new TwoFactorSetupDto(secret, uri);
    }
}

/// <summary>
/// PA-09 minimum: confirm the first code, enable 2FA, end the enrolment session, and return
/// the one and only copy of the recovery codes.
/// </summary>
public sealed record EnableTwoFactorCommand(string Code) : IRequireAuthenticatedCaller, IRequest<TwoFactorRecoveryCodesDto>;

/// <summary>The plaintext codes exist only in this response.</summary>
public sealed record TwoFactorRecoveryCodesDto(IReadOnlyList<string> RecoveryCodes);

public sealed class EnableTwoFactorValidator : AbstractValidator<EnableTwoFactorCommand>
{
    public EnableTwoFactorValidator() =>
        RuleFor(x => x.Code).NotEmpty().Length(6).Matches("^[0-9]{6}$").WithMessage("code must be 6 digits.");
}

public sealed class EnableTwoFactorHandler(
    IIdentityStore store,
    ITotpService totp,
    ISecretProtector protector,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<EnableTwoFactorCommand, TwoFactorRecoveryCodesDto>
{
    public async Task<TwoFactorRecoveryCodesDto> Handle(EnableTwoFactorCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();
        var now = clock.UtcNow;

        var user = await store.FindUserByIdAsync(caller.UserId, cancellationToken)
            ?? throw new UnAuthorizedException();

        if (user.TwoFactorEnabled)
        {
            throw new BusinessRuleException(ErrorCodes.TwoFactorAlreadyEnabled);
        }

        if (user.TwoFactorSecretEncrypted is null
            || !totp.TryVerify(protector.Unprotect(user.TwoFactorSecretEncrypted), request.Code, now, out var step))
        {
            throw new BusinessRuleException(ErrorCodes.TwoFactorInvalid);
        }

        // ONE conditional UPDATE of the account row: concurrent confirmations of the same code
        // give exactly one enrolment and one recovery set (part 6 atomicity proof).
        if (!await store.TryConsumeTwoFactorStepAsync(user.Id, step, now, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.TwoFactorInvalid);
        }

        user.EnableTwoFactor(now);

        // Enrolment rotates the recovery set: any earlier set stops working here.
        var codes = RecoveryCodeGenerator.CreateSet();

        await store.ReplaceRecoveryCodesAsync(
            user.Id,
            codes.Select(code => RecoveryCodeGenerator.Hash(user.Id, code)).ToArray(),
            now,
            cancellationToken);

        // The setup session must not survive enrolment: the next sign-in proves the factor.
        await store.RevokeSessionsAsync(user.Id, Session.RevokedByTwoFactorEnrolment, now, cancellationToken);

        store.AddAudit(AuditLog.Record("TwoFactorEnabled", nameof(UserAccount), user.Id.ToString(), now, user.Id,
            data: $"{{\"recoveryCodes\":{codes.Count}}}"));
        await store.SaveChangesAsync(cancellationToken);

        return new TwoFactorRecoveryCodesDto(codes);
    }
}
