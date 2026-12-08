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
/// `POST /account/switch-role`. S1 supports **customer mode only**: vendor mode needs a
/// company context, and `sessions.active_company_id` arrives with `Company` in S2 (A-6).
/// A caller without `account.switch.customer` (for example `Staff`) is refused.
/// </summary>
public sealed record SwitchRoleCommand(string Role) : IRequireAuthenticatedCaller, IRequest<SwitchRoleResult>;

public sealed record SwitchRoleResult(string ActiveRole);

public sealed class SwitchRoleValidator : AbstractValidator<SwitchRoleCommand>
{
    public SwitchRoleValidator() =>
        RuleFor(x => x.Role).NotEmpty().Must(value => value is "Customer" or "Vendor")
            .WithMessage("role must be Customer or Vendor.");
}

public sealed class SwitchRoleHandler(
    IIdentityStore store,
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

        if (request.Role == "Vendor")
        {
            // No company context exists in S1; enabling this is an S2 change (A-6).
            throw new BusinessRuleException(ErrorCodes.RoleSwitchNotPermitted);
        }

        var session = await store.FindSessionByIdAsync(caller.SessionId, cancellationToken)
            ?? throw new UnAuthorizedException();

        if (session.UserId != caller.UserId || !session.IsActive(now))
        {
            throw new UnAuthorizedException();
        }

        session.SwitchActiveRole(request.Role, now);
        store.AddAudit(AuditLog.Record("RoleSwitched", nameof(Session), session.Id.ToString(), now, caller.UserId));
        await store.SaveChangesAsync(cancellationToken);

        return new SwitchRoleResult(session.ActiveRole);
    }
}
