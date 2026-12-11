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

public sealed record RegisterUserCommand(
    string Email,
    string Password,
    string? FirstName,
    string? LastName,
    string? DisplayName,
    string? Phone,
    string AccountType,
    string PreferredLocale) : IAnonymousRequest, IRequest<AuthOutcome>;

public sealed class RegisterUserValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .MaximumLength(128);

        RuleFor(x => x.AccountType)
            .Must(value => Enum.TryParse<AccountType>(value, ignoreCase: true, out _))
            .WithMessage("accountType must be Individual, Business or Vendor.");

        RuleFor(x => x.PreferredLocale).Must(value => value is "ar" or "en");

        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.DisplayName)
                       || (!string.IsNullOrWhiteSpace(x.FirstName) && !string.IsNullOrWhiteSpace(x.LastName)))
            .WithMessage("Provide displayName, or firstName and lastName.");

        RuleFor(x => x.FirstName).MaximumLength(100);
        RuleFor(x => x.LastName).MaximumLength(100);
        RuleFor(x => x.DisplayName).MaximumLength(201);
        RuleFor(x => x.Phone).MaximumLength(32);
    }
}

public sealed class RegisterUserHandler(
    IIdentityStore store,
    IPasswordHasher passwordHasher,
    ISessionTokenService tokens,
    IVerificationCodeSender codeSender,
    IClock clock) : IRequestHandler<RegisterUserCommand, AuthOutcome>
{
    public async Task<AuthOutcome> Handle(RegisterUserCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var email = UserAccount.NormalizeEmail(request.Email);

        if (await store.EmailExistsAsync(email, cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.EmailAlreadyRegistered);
        }

        if (!string.IsNullOrWhiteSpace(request.Phone)
            && await store.PhoneExistsAsync(request.Phone.Trim(), cancellationToken))
        {
            throw new BusinessRuleException(ErrorCodes.PhoneAlreadyRegistered);
        }

        var (firstName, lastName) = SplitName(request);
        var accountType = Enum.Parse<AccountType>(request.AccountType, ignoreCase: true);

        var user = UserAccount.Register(
            email,
            passwordHasher.Hash(request.Password),
            firstName,
            lastName,
            accountType,
            request.PreferredLocale,
            now);

        // AccountType never grants a role (INV-01/INV-05): onboarding intent only.
        string roleCode = accountType switch
        {
            AccountType.Business => RoleCodes.BusinessBuyer,
            _ => RoleCodes.Customer,
        };

        await store.AddUserAsync(user, [roleCode], cancellationToken);

        await store.AddCustomerProfileAsync(
            CustomerProfile.Create(user.Id, user.DisplayName, null, now),
            cancellationToken);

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

        store.AddAudit(AuditLog.Record("AccountRegistered", nameof(UserAccount), user.Id.ToString(), now, user.Id, roleCode));
        await store.SaveChangesAsync(cancellationToken);

        await codeSender.SendAsync(user.Email, code, VerificationPurpose.EmailVerification, cancellationToken);

        var identity = new IdentityDto(
            user.Id,
            user.Email,
            user.DisplayName,
            [roleCode],
            RoleCodes.Customer,
            accountType.ToString(),
            user.PreferredLanguage,
            EmailVerified: false,
            TwoFactorEnabled: false,
            Permissions.ForRoles([roleCode]));

        return new AuthOutcome(new AuthResultDto(identity, null, new AuthLinksDto(VerifyEmail: true, null, null)), null);
    }

    private static (string FirstName, string LastName) SplitName(RegisterUserCommand request)
    {
        if (!string.IsNullOrWhiteSpace(request.FirstName) && !string.IsNullOrWhiteSpace(request.LastName))
        {
            return (request.FirstName.Trim(), request.LastName.Trim());
        }

        var displayName = (request.DisplayName ?? string.Empty).Trim();
        var space = displayName.IndexOf(' ');

        return space < 0
            ? (displayName, string.Empty)
            : (displayName[..space], displayName[(space + 1)..].Trim());
    }
}
