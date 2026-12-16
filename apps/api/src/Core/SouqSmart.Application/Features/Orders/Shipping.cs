using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Orders;

public sealed record GetShippingAreasQuery() : IAnonymousRequest, IRequest<IReadOnlyList<string>>;

public sealed class GetShippingAreasHandler() : IRequestHandler<GetShippingAreasQuery, IReadOnlyList<string>>
{
    public Task<IReadOnlyList<string>> Handle(GetShippingAreasQuery request, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(new[] { "Cairo", "Alexandria", "Giza" });
}

public sealed record GetShipmentTrackingQuery(Guid Id) : IRequireAuthenticatedCaller, IRequest<ShipmentTrackingDto>;

public sealed record ShipmentTrackingDto(Guid Id, string ShipmentNumber, string Status, string Carrier, string? TrackingNumber, DateTimeOffset? ShippedAt, DateTimeOffset? DeliveredAt);

public sealed class GetShipmentTrackingHandler(IOrderStore orders, ICallerContextAccessor callers) : IRequestHandler<GetShipmentTrackingQuery, ShipmentTrackingDto>
{
    public async Task<ShipmentTrackingDto> Handle(GetShipmentTrackingQuery request, CancellationToken cancellationToken)
    {
        var caller = callers.Caller ?? throw new UnAuthorizedException();
        if (!caller.Has(Permissions.OrderRead)) throw new ForbiddenException();
        var shipment = await orders.FindShipmentAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        // INV-07: only the buyer of the parent order or the owning company may see the shipment.
        // Another owner sees the same answer as a missing row.
        var vendorOrder = await orders.FindVendorOrderByIdAsync(shipment.VendorOrderId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);
        var order = await orders.FindByIdAsync(vendorOrder.OrderId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.NotFound);

        var isBuyer = order.CustomerUserId == caller.UserId;
        var isVendor = caller.ActiveCompanyId == shipment.CompanyId
                       && caller.Has(Permissions.VendorCatalogRead);

        if (!isBuyer && !isVendor)
        {
            throw new NotFoundException(ErrorCodes.NotFound);
        }

        return new ShipmentTrackingDto(shipment.Id, shipment.ShipmentNumber, shipment.Status.ToString(), shipment.Carrier, shipment.TrackingNumber, shipment.ShippedAt, shipment.DeliveredAt);
    }
}