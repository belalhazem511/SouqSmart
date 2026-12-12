using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Orders;

public sealed record ListVendorOrdersQuery(
    string? Status,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string? Query,
    string? Sort,
    int PageIndex,
    int PageSize) : IRequireAuthenticatedCaller, IRequest<PaginatedResponse<VendorOrderSummaryDto>>;

public sealed class ListVendorOrdersHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<ListVendorOrdersQuery, PaginatedResponse<VendorOrderSummaryDto>>
{
    public async Task<PaginatedResponse<VendorOrderSummaryDto>> Handle(ListVendorOrdersQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorCatalogRead)) throw new ForbiddenException();
        var companyId = caller.RequireActiveCompanyId();
        var (items, total) = await orders.ListVendorOrdersAsync(companyId, request.Status, request.From, request.To, request.Query, request.Sort ?? "placedAt:desc", request.PageIndex, request.PageSize, cancellationToken);
        var data = items.Select(v => new VendorOrderSummaryDto(v.Id, v.VendorOrderNumber, v.CompanyId, v.Status.ToString(), v.Subtotal, v.CommissionTotal, v.VendorPayableTotal, v.ShippedAt, v.DeliveredAt)).ToArray();
        return new PaginatedResponse<VendorOrderSummaryDto>(request.PageIndex, request.PageSize, total, data);
    }
}

public sealed record GetVendorOrderQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<VendorOrderSummaryDto>;

public sealed class GetVendorOrderHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<GetVendorOrderQuery, VendorOrderSummaryDto>
{
    public async Task<VendorOrderSummaryDto> Handle(GetVendorOrderQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorCatalogRead)) throw new ForbiddenException();
        var companyId = caller.RequireActiveCompanyId();
        var vo = await orders.FindVendorOrderAsync(request.Id, companyId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        return new VendorOrderSummaryDto(vo.Id, vo.VendorOrderNumber, vo.CompanyId, vo.Status.ToString(), vo.Subtotal, vo.CommissionTotal, vo.VendorPayableTotal, vo.ShippedAt, vo.DeliveredAt);
    }
}

public sealed record UpdateVendorOrderStatusCommand(Guid Id, string Status, string? Reason) : IRequireAuthenticatedCaller, IRequest<VendorOrderSummaryDto>;

public sealed class UpdateVendorOrderStatusHandler(IOrderStore orders, ICallerContextAccessor callers, TimeProvider clock) : IRequestHandler<UpdateVendorOrderStatusCommand, VendorOrderSummaryDto>
{
    public async Task<VendorOrderSummaryDto> Handle(UpdateVendorOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.VendorCatalogWrite)) throw new ForbiddenException();
        var companyId = caller.RequireActiveCompanyId();
        var vo = await orders.FindVendorOrderAsync(request.Id, companyId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var status = Enum.Parse<VendorOrderStatus>(request.Status, true);
        vo.SetStatus(status, clock.GetUtcNow(), request.Reason);
        await orders.UpdateVendorOrderAsync(vo, cancellationToken);
        await orders.AddStatusHistoryAsync(OrderStatusHistory.ForVendorOrder(vo.Id, vo.Status.ToString(), status.ToString(), caller.UserId, request.Reason, clock.GetUtcNow()), cancellationToken);
        await orders.SaveChangesAsync(cancellationToken);
        return new VendorOrderSummaryDto(vo.Id, vo.VendorOrderNumber, vo.CompanyId, vo.Status.ToString(), vo.Subtotal, vo.CommissionTotal, vo.VendorPayableTotal, vo.ShippedAt, vo.DeliveredAt);
    }
}