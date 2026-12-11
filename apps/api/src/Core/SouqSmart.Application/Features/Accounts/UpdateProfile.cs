using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Accounts;

/// <summary>
/// `PATCH /account/profile`. Email, phone verification and roles are not patchable here:
/// email changes need their own verified flow (PA-10/PA-11, deferred).
/// </summary>
public sealed record UpdateProfileCommand(
    string? DisplayName,
    string? FirstName,
    string? LastName,
    string? Phone,
    string? PreferredLocale,
    string? FullNameAr,
    string? FullNameEn,
    DateOnly? BirthDate,
    string? CompanyNameAr,
    string? CompanyNameEn,
    string? TaxId,
    string? Industry) : IRequirePermission, IRequest<ProfileDto>
{
    public string Permission => Permissions.ProfileWrite;
}

public sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.FirstName).MaximumLength(100);
        RuleFor(x => x.LastName).MaximumLength(100);
        RuleFor(x => x.DisplayName).MaximumLength(201);
        RuleFor(x => x.Phone).MaximumLength(32);
        RuleFor(x => x.PreferredLocale).Must(value => value is null or "ar" or "en");
        RuleFor(x => x.FullNameAr).MaximumLength(200);
        RuleFor(x => x.FullNameEn).MaximumLength(200);
        RuleFor(x => x.CompanyNameAr).MaximumLength(200);
        RuleFor(x => x.CompanyNameEn).MaximumLength(200);
        RuleFor(x => x.TaxId).MaximumLength(50);
        RuleFor(x => x.Industry).MaximumLength(100);
        RuleFor(x => x.BirthDate).LessThan(DateOnly.FromDateTime(DateTime.UtcNow))
            .When(x => x.BirthDate is not null)
            .WithMessage("birthDate must be in the past.");
    }
}

public sealed class UpdateProfileHandler(
    IIdentityStore store,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<UpdateProfileCommand, ProfileDto>
{
    public async Task<ProfileDto> Handle(UpdateProfileCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();
        var now = clock.UtcNow;

        var user = await store.FindUserByIdAsync(caller.UserId, cancellationToken)
            ?? throw new NotFoundException();

        var (firstName, lastName) = ResolveName(request, user);

        if (request.Phone is not null
            && !string.IsNullOrWhiteSpace(request.Phone)
            && !string.Equals(request.Phone.Trim(), user.Phone, StringComparison.Ordinal))
        {
            if (await store.PhoneExistsAsync(request.Phone.Trim(), cancellationToken))
            {
                throw new BusinessRuleException(ErrorCodes.PhoneAlreadyRegistered);
            }
        }

        user.UpdateProfile(firstName, lastName, request.Phone ?? user.Phone,
            request.PreferredLocale ?? user.PreferredLanguage, now);

        var customer = await store.FindCustomerProfileAsync(user.Id, cancellationToken);

        if (customer is not null && (request.FullNameAr is not null || request.FullNameEn is not null || request.BirthDate is not null))
        {
            customer.Update(
                request.FullNameAr ?? customer.FullNameAr,
                request.FullNameEn ?? customer.FullNameEn,
                request.BirthDate ?? customer.BirthDate,
                now);
        }

        var business = await store.FindBusinessProfileAsync(user.Id, cancellationToken);

        if (business is not null && (request.CompanyNameAr is not null || request.CompanyNameEn is not null
            || request.TaxId is not null || request.Industry is not null))
        {
            business.Update(
                request.CompanyNameAr ?? business.LegalNameAr,
                request.CompanyNameEn ?? business.LegalNameEn,
                request.TaxId ?? business.TaxRegistrationNumber,
                request.Industry ?? business.Industry,
                now);
        }

        store.AddAudit(AuditLog.Record("ProfileUpdated", nameof(UserAccount), user.Id.ToString(), now, user.Id));
        await store.SaveChangesAsync(cancellationToken);

        return ProfileMapping.ToDto(user, customer, business);
    }

    private static (string FirstName, string LastName) ResolveName(UpdateProfileCommand request, UserAccount user)
    {
        if (request.FirstName is not null || request.LastName is not null)
        {
            return (request.FirstName ?? user.FirstName, request.LastName ?? user.LastName);
        }

        if (string.IsNullOrWhiteSpace(request.DisplayName))
        {
            return (user.FirstName, user.LastName);
        }

        var displayName = request.DisplayName.Trim();
        var space = displayName.IndexOf(' ');

        return space < 0
            ? (displayName, string.Empty)
            : (displayName[..space], displayName[(space + 1)..].Trim());
    }
}
