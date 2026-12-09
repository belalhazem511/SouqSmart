using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Accounts;

/// <summary>
/// `POST /account/switch-role`. Customer mode is always available to a customer; vendor mode
/// needs a valid company context (A-6), which the server resolves from `CompanyMembership`.
/// `companyId` may only disambiguate between several memberships; it is never trusted as scope.
/// </summary>
public sealed record SwitchRoleCommand(string Role, Guid? CompanyId = null)
    : IRequireAuthenticatedCaller, IRequest<SwitchRoleResult>;

public sealed record SwitchRoleResult(string ActiveRole, Guid? ActiveCompanyId);

public sealed class SwitchRoleValidator : AbstractValidator<SwitchRoleCommand>
{
    public SwitchRoleValidator() =>
        RuleFor(x => x.Role).NotEmpty().Must(value => value is "Customer" or "Vendor")
            .WithMessage("role must be Customer or Vendor.");
}

public sealed class SwitchRoleHandler(
    IIdentityStore store,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    IClock clock) : IRequestHandler<SwitchRoleCommand, SwitchRoleResult>
{
    public async Task<SwitchRoleResult> Handle(SwitchRoleCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller ?? throw new UnAuthorizedException();
        var now = clock.UtcNow;

        var required = request.Role == "Vendor"
            ? Permissions.AccountSwitchVendor
            : Permissions.AccountSwitchCustomer;

        if (!caller.Has(required))
        {
            throw new ForbiddenException();
        }

        var session = await store.FindSessionByIdAsync(caller.SessionId, cancellationToken)
            ?? throw new UnAuthorizedException();

        if (session.UserId != caller.UserId || !session.IsActive(now))
        {
            throw new UnAuthorizedException();
        }

        if (request.Role != "Vendor")
        {
            session.SwitchActiveRole(RoleCodes.Customer, now);
            session.SetActiveCompany(null, now);
            store.AddAudit(AuditLog.Record("RoleSwitched", nameof(Session), session.Id.ToString(), now, caller.UserId));
            await store.SaveChangesAsync(cancellationToken);

            return new SwitchRoleResult(session.ActiveRole, null);
        }

        var memberships = await companies.ListActiveMembershipsAsync(caller.UserId, cancellationToken);

        if (memberships.Count == 0)
        {
            throw new BusinessRuleException(ErrorCodes.MembershipRequired);
        }

        CompanyMembership membership;

        if (request.CompanyId is not null)
        {
            // A company the caller does not belong to is indistinguishable from a missing one.
            membership = memberships.FirstOrDefault(candidate => candidate.CompanyId == request.CompanyId.Value)
                ?? throw new NotFoundException();
        }
        else if (memberships.Count == 1)
        {
            membership = memberships[0];
        }
        else
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var company = await companies.FindByIdAsync(membership.CompanyId, cancellationToken)
            ?? throw new NotFoundException();

        // Vendor mode is available while the company is being onboarded (draft, in review,
        // rejected, suspended): the vendor must be able to upload and submit. An archived
        // company has no context at all. What each state *allows* is decided by the handlers.
        if (company.Status == CompanyStatus.Archived)
        {
            throw new BusinessRuleException(ErrorCodes.CompanyNotActive);
        }

        session.SwitchActiveRole(RoleCodes.Vendor, now);
        session.SetActiveCompany(company.Id, now);

        store.AddAudit(AuditLog.Record("RoleSwitched", nameof(Session), session.Id.ToString(), now, caller.UserId,
            data: $"{{\"companyId\":\"{company.Id}\"}}"));
        await store.SaveChangesAsync(cancellationToken);

        return new SwitchRoleResult(session.ActiveRole, company.Id);
    }
}
