using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Quotations;

/// <summary>PA-22: admin assigns companies to a Submitted request, which opens it (INV-50).</summary>
public sealed record AssignQuotationCommand(Guid Id, IReadOnlyList<Guid>? CompanyIds)
    : IRequireAuthenticatedCaller, IRequest<QuotationDetailDto>;

public sealed class AssignQuotationHandler(
    IQuotationStore store,
    ICallerContextAccessor callers) : IRequestHandler<AssignQuotationCommand, QuotationDetailDto>
{
    public async Task<QuotationDetailDto> Handle(AssignQuotationCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.AdminQuotationsManage)) throw new ForbiddenException();

        var companyIds = (request.CompanyIds ?? []).Distinct().ToArray();
        if (companyIds.Length == 0) throw new BusinessRuleException(ErrorCodes.ValidationError);

        await using var transaction = await store.BeginTransactionAsync(cancellationToken);
        var now = await store.GetTransactionNowAsync(cancellationToken);

        var row = await store.LockRequestAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        if (row.Status is not (QuotationRequestStatus.Submitted or QuotationRequestStatus.Open))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        // An assignment cannot be made to a quotation that is already past its expiry, even if the
        // expiry sweep has not yet moved its status; the database clock decides.
        if (now >= row.ExpiresAt)
        {
            throw new BusinessRuleException(ErrorCodes.QuotationExpired);
        }

        var existing = (await store.ListRecipientsAsync(row.Id, cancellationToken))
            .Select(recipient => recipient.CompanyId)
            .ToHashSet();

        var toAdd = new List<QuotationRecipient>();
        foreach (var companyId in companyIds)
        {
            var company = await store.FindCompanyAsync(companyId, cancellationToken)
                ?? throw new NotFoundException(ErrorCodes.NotFound);
            if (company.Status != CompanyStatus.Approved)
            {
                throw new BusinessRuleException(ErrorCodes.CompanyNotApproved);
            }

            if (existing.Contains(companyId)) continue;
            toAdd.Add(QuotationRecipient.Invite(row.Id, companyId, now));
            existing.Add(companyId);
        }

        if (existing.Count == 0) throw new BusinessRuleException(ErrorCodes.Conflict);

        if (toAdd.Count > 0) await store.AddRecipientsAsync(toAdd, cancellationToken);
        if (row.Status == QuotationRequestStatus.Submitted) row.Open(now);

        await store.AddAuditAsync(
            AuditLog.Record("QuotationAssigned", nameof(QuotationRequest), row.Id.ToString(), now, caller.UserId),
            cancellationToken);
        await store.SaveChangesAsync(cancellationToken);

        var detail = await QuotationDetailBuilder.BuildAsync(store, row, false, true, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return detail;
    }
}
