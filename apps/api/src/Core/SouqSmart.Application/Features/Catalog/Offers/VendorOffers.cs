using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Catalog.Offers;

/// <summary>
/// The seller guard of the offers cluster. It is the governance guard plus one rule: a company
/// whose selling is paused can read its offers but can never publish or change one (A-2). The
/// company id always comes from the session membership, never from the request.
/// </summary>
internal static class OffersSupport
{
    public static async Task<Company> RequireSellerAsync(
        ICallerContextAccessor callerAccessor,
        ICompanyStore companies,
        CancellationToken cancellationToken,
        bool forWriting)
    {
        // Resolve the company without the generic governance write gate, so an approved but
        // paused company receives the specific `SELLING_PAUSED` code the offer contract documents
        // instead of the broader `COMPANY_NOT_ACTIVE`. The checks below are the same ones; only
        // the pause case is separated so the caller can tell a pause from a status block.
        var company = await GovernanceSupport.RequireCompanyAsync(
            callerAccessor, companies, cancellationToken, false);

        if (!forWriting)
        {
            return company;
        }

        var caller = callerAccessor.Caller!;

        if (caller.CompanyRole is not (CompanyMembershipRole.Owner or CompanyMembershipRole.Manager))
        {
            throw new ForbiddenException();
        }

        if (company.Status != CompanyStatus.Approved)
        {
            throw new BusinessRuleException(ErrorCodes.CompanyNotActive);
        }

        if (company.SellingPaused)
        {
            throw new BusinessRuleException(ErrorCodes.SellingPaused);
        }

        return company;
    }
}

/// <summary>`GET /vendor/offers`.</summary>
public sealed record ListVendorOffersQuery(
    string[] Statuses,
    Guid? ProductId,
    Guid? VariantId,
    bool LowStockOnly,
    string? Q,
    string Sort,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<VendorOfferDto>>
{
    public string Permission => Permissions.VendorCatalogRead;
}

public sealed class ListVendorOffersValidator : AbstractValidator<ListVendorOffersQuery>
{
    private static readonly string[] Sorts = ["updatedAt", "price", "sku"];

    public ListVendorOffersValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Sort).Must(value => Sorts.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("sort must be updatedAt, price or sku.");
        RuleForEach(x => x.Statuses).Must(value => Enum.TryParse<OfferStatus>(value, true, out _))
            .WithMessage("status is not an offer status.");
    }
}

public sealed class ListVendorOffersHandler(
    IOffersStore store,
    ICallerContextAccessor callerAccessor,
    ICompanyStore companies)
    : IRequestHandler<ListVendorOffersQuery, PaginatedResponse<VendorOfferDto>>
{
    public async Task<PaginatedResponse<VendorOfferDto>> Handle(
        ListVendorOffersQuery request,
        CancellationToken cancellationToken)
    {
        var company = await OffersSupport.RequireSellerAsync(callerAccessor, companies, cancellationToken, false);

        var (items, total) = await store.ListVendorOffersAsync(
            new VendorOfferFilter(
                company.Id,
                request.Statuses,
                request.ProductId,
                request.VariantId,
                request.LowStockOnly,
                request.Q,
                request.Sort,
                request.PageIndex,
                request.PageSize),
            cancellationToken);

        return new PaginatedResponse<VendorOfferDto>(
            request.PageIndex, request.PageSize, total, items.Select(row => row.ToVendorDto()));
    }
}

/// <summary>`POST /vendor/products/{productId}/offers` — the offer and its opening stock in one transaction.</summary>
public sealed record CreateVendorOfferCommand(
    Guid ProductId,
    Guid VariantId,
    decimal Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? MaxOrderQuantity,
    int? InitialQuantity,
    int? LowStockThreshold,
    int? LeadTimeMinDays,
    int? LeadTimeMaxDays,
    bool? Publish) : IRequirePermission, IRequest<VendorOfferDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class CreateVendorOfferValidator : AbstractValidator<CreateVendorOfferCommand>
{
    public CreateVendorOfferValidator()
    {
        RuleFor(x => x.Price).GreaterThan(0).LessThanOrEqualTo(9_999_999_999_999_999.99m);
        RuleFor(x => x.CompareAtPrice).GreaterThan(0).When(x => x.CompareAtPrice is not null);
        RuleFor(x => x.MinOrderQuantity ?? 1).GreaterThanOrEqualTo(1);
        RuleFor(x => x.MaxOrderQuantity).GreaterThanOrEqualTo(x => x.MinOrderQuantity ?? 1)
            .When(x => x.MaxOrderQuantity is not null);
        RuleFor(x => x.InitialQuantity ?? 0).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LowStockThreshold ?? Inventory.DefaultLowStockThreshold).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LeadTimeMinDays ?? 0).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LeadTimeMaxDays).GreaterThanOrEqualTo(x => x.LeadTimeMinDays ?? 0)
            .When(x => x.LeadTimeMaxDays is not null);
    }
}

public sealed class CreateVendorOfferHandler(
    IOffersStore offers,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    TimeProvider clock) : IRequestHandler<CreateVendorOfferCommand, VendorOfferDto>
{
    public async Task<VendorOfferDto> Handle(CreateVendorOfferCommand request, CancellationToken cancellationToken)
    {
        var company = await OffersSupport.RequireSellerAsync(callerAccessor, companies, cancellationToken, true);
        var now = clock.GetUtcNow();

        var product = await offers.FindProductWithVariantsAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException();

        // A company may only offer a product the catalog already publishes (INV-13).
        if (product.Status != ProductStatus.Published)
        {
            throw new BusinessRuleException(ErrorCodes.ProductNotPublished);
        }

        if (!await offers.VariantBelongsToProductAsync(request.ProductId, request.VariantId, cancellationToken))
        {
            throw new NotFoundException();
        }

        if (await offers.FindCompanyOfferForVariantAsync(company.Id, request.VariantId, cancellationToken) is not null)
        {
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }

        var offer = SellerOffer.Create(
            request.ProductId,
            request.VariantId,
            company.Id,
            request.Price,
            request.CompareAtPrice,
            request.MinOrderQuantity ?? 1,
            request.MaxOrderQuantity,
            request.LeadTimeMinDays,
            request.LeadTimeMaxDays,
            request.Publish ?? true,
            now);

        var inventory = Inventory.Create(
            offer.Id,
            company.Id,
            request.VariantId,
            request.InitialQuantity ?? 0,
            request.LowStockThreshold ?? Inventory.DefaultLowStockThreshold,
            now);

        await offers.AddOfferAsync(offer, cancellationToken);
        await offers.AddInventoryAsync(inventory, cancellationToken);

        if (inventory.QuantityOnHand > 0)
        {
            // The row already carries the opening quantity, so the ledger records it, nothing is added.
            await offers.AddTransactionAsync(
                InventoryTransaction.ForHold(
                    inventory.Id,
                    offer.Id,
                    InventoryTransactionType.StockIn,
                    inventory.QuantityOnHand,
                    inventory.QuantityOnHand,
                    null,
                    now,
                    "Opening stock",
                    callerAccessor.Caller?.UserId),
                cancellationToken);
        }

        // One SaveChanges: the offer, its inventory and the opening ledger row commit together.
        await offers.SaveChangesAsync(cancellationToken);

        var row = await offers.FindVendorOfferAsync(company.Id, offer.Id, cancellationToken)
            ?? throw new NotFoundException();

        return row.ToVendorDto();
    }
}

/// <summary>`PATCH /vendor/offers/{offerId}`. The stock quantity is not a field of this route.</summary>
public sealed record UpdateVendorOfferCommand(
    Guid OfferId,
    decimal? Price,
    decimal? CompareAtPrice,
    int? MinOrderQuantity,
    int? MaxOrderQuantity,
    string? Status,
    int? LowStockThreshold,
    int? LeadTimeMinDays,
    int? LeadTimeMaxDays) : IRequirePermission, IRequest<VendorOfferDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class UpdateVendorOfferValidator : AbstractValidator<UpdateVendorOfferCommand>
{
    public UpdateVendorOfferValidator()
    {
        RuleFor(x => x.Price).GreaterThan(0).When(x => x.Price is not null);
        RuleFor(x => x.CompareAtPrice).GreaterThan(0).When(x => x.CompareAtPrice is not null);
        RuleFor(x => x.MinOrderQuantity).GreaterThanOrEqualTo(1).When(x => x.MinOrderQuantity is not null);
        RuleFor(x => x.LowStockThreshold).GreaterThanOrEqualTo(0).When(x => x.LowStockThreshold is not null);
        RuleFor(x => x.Status).Must(value => Enum.TryParse<OfferStatus>(value, true, out _))
            .When(x => x.Status is not null)
            .WithMessage("status is not an offer status.");
    }
}

public sealed class UpdateVendorOfferHandler(
    IOffersStore offers,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    TimeProvider clock) : IRequestHandler<UpdateVendorOfferCommand, VendorOfferDto>
{
    public async Task<VendorOfferDto> Handle(UpdateVendorOfferCommand request, CancellationToken cancellationToken)
    {
        var company = await OffersSupport.RequireSellerAsync(callerAccessor, companies, cancellationToken, true);
        var now = clock.GetUtcNow();

        var row = await offers.FindVendorOfferAsync(company.Id, request.OfferId, cancellationToken)
            ?? throw new NotFoundException();

        row.Offer.Update(
            request.Price,
            request.CompareAtPrice,
            request.MinOrderQuantity,
            request.MaxOrderQuantity,
            request.LeadTimeMinDays,
            request.LeadTimeMaxDays,
            request.Status,
            now);

        if (request.LowStockThreshold is { } threshold)
        {
            row.Inventory.SetThreshold(threshold, now);
        }

        await offers.SaveChangesAsync(cancellationToken);

        return (await offers.FindVendorOfferAsync(company.Id, row.Offer.Id, cancellationToken))!.ToVendorDto();
    }
}

/// <summary>`POST /vendor/offers/{offerId}/archive`. The row stays; the ledger and orders still point at it.</summary>
public sealed record ArchiveVendorOfferCommand(Guid OfferId, bool Force)
    : IRequirePermission, IRequest<ArchiveOfferResult>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class ArchiveVendorOfferHandler(
    IOffersStore offers,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    TimeProvider clock) : IRequestHandler<ArchiveVendorOfferCommand, ArchiveOfferResult>
{
    public async Task<ArchiveOfferResult> Handle(
        ArchiveVendorOfferCommand request,
        CancellationToken cancellationToken)
    {
        var company = await OffersSupport.RequireSellerAsync(callerAccessor, companies, cancellationToken, true);
        var now = clock.GetUtcNow();

        var row = await offers.FindVendorOfferAsync(company.Id, request.OfferId, cancellationToken)
            ?? throw new NotFoundException();

        var active = await offers.CountActiveReservationsAsync(row.Offer.Id, cancellationToken);

        // Archiving with live holds would strand reserved stock behind an invisible offer.
        if (active > 0 && !request.Force)
        {
            throw new BusinessRuleException(ErrorCodes.Conflict);
        }

        row.Offer.Archive(now);
        offers.AddAudit(AuditLog.Record(
            "catalog.offer.archived",
            "SellerOffer",
            row.Offer.Id.ToString(),
            now,
            actorUserId: callerAccessor.Caller?.UserId));

        await offers.SaveChangesAsync(cancellationToken);

        return new ArchiveOfferResult(row.Offer.Id, row.Offer.Status.ToString());
    }
}
