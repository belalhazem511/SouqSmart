using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog.Offers;

public sealed record ReservationDto(
    Guid Id,
    Guid OfferId,
    Guid InventoryId,
    int Quantity,
    string Status,
    DateTimeOffset ExpiresAt);

/// <summary>
/// The internal use case S6 will call from checkout (INV-16, RACE-01, RACE-11).
///
/// It is not a public route: the caller is another slice, not a browser. It validates the offer and
/// the order limits, then lets the database decide whether the stock is there. The same
/// idempotency key always returns the same hold, so a retried checkout never takes stock twice.
/// </summary>
public sealed record ReserveStockCommand(
    Guid OfferId,
    int Quantity,
    string? IdempotencyKey,
    TimeSpan? TimeToLive) : IInternalSystemRequest, IRequest<ReservationDto>;

public sealed class ReserveStockValidator : AbstractValidator<ReserveStockCommand>
{
    public ReserveStockValidator()
    {
        RuleFor(x => x.OfferId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.TimeToLive!.Value.TotalSeconds).GreaterThanOrEqualTo(30)
            .When(x => x.TimeToLive is not null);
    }
}

public sealed class ReserveStockHandler(IOffersStore offers, IStockStore stock, TimeProvider clock)
    : IRequestHandler<ReserveStockCommand, ReservationDto>
{
    /// <summary>The default hold: long enough for a checkout, short enough to free abandoned carts.</summary>
    public static readonly TimeSpan DefaultTimeToLive = TimeSpan.FromMinutes(15);

    public async Task<ReservationDto> Handle(ReserveStockCommand request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        if (request.IdempotencyKey is { Length: > 0 } key
            && await offers.FindReservationByKeyAsync(key.Trim(), cancellationToken) is { } existing)
        {
            return new ReservationDto(
                existing.Id,
                existing.SellerOfferId,
                existing.InventoryId,
                existing.Quantity,
                existing.Status.ToString(),
                existing.ExpiresAt);
        }

        var offer = await offers.FindPurchasableOfferAsync(request.OfferId, cancellationToken)
            ?? throw new BusinessRuleException(ErrorCodes.ProductNotPublished);

        if (request.Quantity < offer.Offer.MinOrderQuantity
            || (offer.Offer.MaxOrderQuantity is { } max && request.Quantity > max))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var reservation = await stock.CreateReservationAsync(
            offer.Offer.Id,
            offer.Inventory.Id,
            request.Quantity,
            request.TimeToLive ?? DefaultTimeToLive,
            request.IdempotencyKey,
            now,
            cancellationToken);

        if (reservation is null)
        {
            throw new BusinessRuleException(ErrorCodes.InsufficientStock);
        }

        return new ReservationDto(
            reservation.Id,
            reservation.SellerOfferId,
            reservation.InventoryId,
            reservation.Quantity,
            reservation.Status.ToString(),
            reservation.ExpiresAt);
    }
}

/// <summary>Release a hold early (a cancelled checkout). Releasing twice is a no-op.</summary>
public sealed record ReleaseStockReservationCommand(Guid ReservationId) : IInternalSystemRequest, IRequest<bool>;

public sealed class ReleaseStockReservationHandler(IStockStore stock, TimeProvider clock)
    : IRequestHandler<ReleaseStockReservationCommand, bool>
{
    public Task<bool> Handle(ReleaseStockReservationCommand request, CancellationToken cancellationToken) =>
        stock.ReleaseReservationAsync(request.ReservationId, clock.GetUtcNow(), cancellationToken);
}

/// <summary>Confirm a hold (payment accepted). Reserving again after the TTL lost the race → `false`.</summary>
public sealed record ConfirmStockReservationCommand(Guid ReservationId) : IInternalSystemRequest, IRequest<bool>;

public sealed class ConfirmStockReservationHandler(IStockStore stock, TimeProvider clock)
    : IRequestHandler<ConfirmStockReservationCommand, bool>
{
    public Task<bool> Handle(ConfirmStockReservationCommand request, CancellationToken cancellationToken) =>
        stock.ConfirmReservationAsync(request.ReservationId, clock.GetUtcNow(), cancellationToken);
}

/// <summary>
/// The expiry sweep of Phase 3. It runs on the worker, not on a request: a crashed or delayed run
/// only delays the release. The claim is idempotent (`status = 'Active'` predicate), so two workers
/// never release the same hold, and one failed row does not stop the batch.
/// <para>
/// It is an <see cref="IInternalSystemRequest"/>: a background worker has no session caller, and no
/// controller accepts or dispatches this type.
/// </para>
/// </summary>
public sealed record ExpireReservationsCommand(int BatchSize)
    : IInternalSystemRequest, IRequest<ExpirySweepResult>;

public sealed class ExpireReservationsHandler(IStockStore stock, TimeProvider clock)
    : IRequestHandler<ExpireReservationsCommand, ExpirySweepResult>
{
    public Task<ExpirySweepResult> Handle(
        ExpireReservationsCommand request,
        CancellationToken cancellationToken) =>
        stock.ExpireDueReservationsAsync(clock.GetUtcNow(), request.BatchSize, cancellationToken);
}
