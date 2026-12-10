using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog.Offers;

/// <summary>`GET /products/{productId}/offers`: every offer a shopper may buy, cheapest first.</summary>
public sealed record GetProductOffersQuery(Guid ProductId, Guid? VariantId, bool InStockOnly)
    : IAnonymousRequest, IRequest<IReadOnlyList<PublicOfferDto>>;

public sealed class GetProductOffersHandler(IOffersStore offers)
    : IRequestHandler<GetProductOffersQuery, IReadOnlyList<PublicOfferDto>>
{
    public async Task<IReadOnlyList<PublicOfferDto>> Handle(
        GetProductOffersQuery request,
        CancellationToken cancellationToken)
    {
        if (await offers.FindPublishedProductAsync(request.ProductId, cancellationToken) is null)
        {
            throw new NotFoundException();
        }

        var (items, _) = await offers.ListPublicOffersAsync(request.ProductId, cancellationToken);

        // Already ordered by price, then id, by the store.
        return items
            .Where(row => request.VariantId is null || row.Offer.ProductVariantId == request.VariantId)
            .Where(row => !request.InStockOnly
                          || row.Inventory.QuantityOnHand - row.Inventory.QuantityReserved > 0)
            .Select(row => row.ToPublicDto())
            .ToArray();
    }
}

/// <summary>`POST /products/{productId}/stock-alerts`: tell me when this offer has stock again.</summary>
public sealed record CreateStockAlertCommand(Guid ProductId, Guid OfferId, string? Email)
    : IAnonymousRequest, IRequest<StockAlertDto>;

public sealed class CreateStockAlertValidator : AbstractValidator<CreateStockAlertCommand>
{
    public CreateStockAlertValidator()
    {
        RuleFor(x => x.OfferId).NotEmpty();
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}

public sealed class CreateStockAlertHandler(
    IOffersStore offers,
    ICallerContextAccessor callerAccessor,
    TimeProvider clock) : IRequestHandler<CreateStockAlertCommand, StockAlertDto>
{
    public async Task<StockAlertDto> Handle(CreateStockAlertCommand request, CancellationToken cancellationToken)
    {
        var caller = callerAccessor.Caller;
        var userId = caller?.UserId;
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();

        if (userId is null && email is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var offer = await offers.FindPurchasableOfferAsync(request.OfferId, cancellationToken);

        if (offer is null || offer.Offer.ProductId != request.ProductId)
        {
            throw new NotFoundException();
        }

        if (offer.Inventory.QuantityOnHand - offer.Inventory.QuantityReserved > 0)
        {
            // Nothing to wait for: the offer is in stock right now.
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }

        if (await offers.FindStockAlertAsync(request.OfferId, userId, email, cancellationToken) is not null)
        {
            throw new BusinessRuleException(ErrorCodes.StockAlertExists);
        }

        var alert = StockAlert.Create(request.OfferId, userId, email, clock.GetUtcNow());
        await offers.AddStockAlertAsync(alert, cancellationToken);
        await offers.SaveChangesAsync(cancellationToken);

        return new StockAlertDto(alert.Id, request.OfferId, alert.Status.ToString());
    }
}
