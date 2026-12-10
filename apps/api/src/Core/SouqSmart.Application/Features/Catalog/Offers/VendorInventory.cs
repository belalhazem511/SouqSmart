using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;

namespace SouqSmart.Application.Features.Catalog.Offers;

/// <summary>`GET /vendor/inventory`.</summary>
public sealed record ListVendorInventoryQuery(
    Guid? ProductId,
    Guid? VariantId,
    bool LowStockOnly,
    bool OutOfStockOnly,
    string Sort,
    int PageIndex,
    int PageSize) : IRequirePermission, IRequest<PaginatedResponse<InventoryRowDto>>
{
    public string Permission => Permissions.VendorCatalogRead;
}

public sealed class ListVendorInventoryValidator : AbstractValidator<ListVendorInventoryQuery>
{
    private static readonly string[] Sorts = ["sku", "available", "updatedAt"];

    public ListVendorInventoryValidator()
    {
        RuleFor(x => x.PageIndex).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Sort).Must(value => Sorts.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("sort must be sku, available or updatedAt.");
    }
}

public sealed class ListVendorInventoryHandler(
    IOffersStore store,
    ICallerContextAccessor callerAccessor,
    ICompanyStore companies)
    : IRequestHandler<ListVendorInventoryQuery, PaginatedResponse<InventoryRowDto>>
{
    public async Task<PaginatedResponse<InventoryRowDto>> Handle(
        ListVendorInventoryQuery request,
        CancellationToken cancellationToken)
    {
        var company = await OffersSupport.RequireSellerAsync(callerAccessor, companies, cancellationToken, false);

        var (items, total) = await store.ListInventoryAsync(
            new VendorInventoryFilter(
                company.Id,
                request.ProductId,
                request.VariantId,
                request.LowStockOnly,
                request.OutOfStockOnly,
                request.Sort,
                request.PageIndex,
                request.PageSize),
            cancellationToken);

        return new PaginatedResponse<InventoryRowDto>(
            request.PageIndex, request.PageSize, total, items.Select(row => row.ToDto()));
    }
}

/// <summary>
/// `PATCH /vendor/inventory/{inventoryId}`. `setQuantity` and `adjustBy` are exclusive, and both go
/// through the atomic conditional update: a value below the reserved quantity is refused (RACE-11).
/// </summary>
public sealed record UpdateVendorInventoryCommand(
    Guid InventoryId,
    int? SetQuantity,
    int? AdjustBy,
    string Reason,
    string? Note,
    int? LowStockThreshold,
    int? ExpectedVersion) : IRequirePermission, IRequest<InventoryRowDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class UpdateVendorInventoryValidator : AbstractValidator<UpdateVendorInventoryCommand>
{
    private static readonly string[] Reasons =
        ["received", "adjustment", "correction", "customerReturn", "damaged", "lost"];

    public UpdateVendorInventoryValidator()
    {
        RuleFor(x => x).Must(x => x.SetQuantity is not null ^ x.AdjustBy is not null)
            .WithMessage("Provide exactly one of setQuantity or adjustBy.");
        RuleFor(x => x.SetQuantity).GreaterThanOrEqualTo(0).When(x => x.SetQuantity is not null);
        RuleFor(x => x.AdjustBy).NotEqual(0).When(x => x.AdjustBy is not null);
        RuleFor(x => x.Reason).NotEmpty()
            .Must(value => Reasons.Contains(value, StringComparer.OrdinalIgnoreCase))
            .WithMessage("reason must be received, adjustment, correction, customerReturn, damaged or lost.");
        RuleFor(x => x.LowStockThreshold).GreaterThanOrEqualTo(0).When(x => x.LowStockThreshold is not null);
    }
}

public sealed class UpdateVendorInventoryHandler(
    IOffersStore offers,
    IStockStore stock,
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    TimeProvider clock) : IRequestHandler<UpdateVendorInventoryCommand, InventoryRowDto>
{
    public async Task<InventoryRowDto> Handle(
        UpdateVendorInventoryCommand request,
        CancellationToken cancellationToken)
    {
        var company = await OffersSupport.RequireSellerAsync(callerAccessor, companies, cancellationToken, true);
        var now = clock.GetUtcNow();

        var row = await offers.FindInventoryAsync(company.Id, request.InventoryId, cancellationToken)
            ?? throw new NotFoundException();

        if (request.ExpectedVersion is { } expected
            && expected != row.Inventory.Version)
        {
            throw new BusinessRuleException(ErrorCodes.ConcurrencyConflict);
        }

        var delta = request.SetQuantity is { } target
            ? target - row.Inventory.QuantityOnHand
            : request.AdjustBy!.Value;

        if (delta != 0)
        {
            var after = await stock.TryRecordStockAsync(
                row.Inventory,
                delta,
                Type(request.Reason),
                request.Reason,
                callerAccessor.Caller?.UserId,
                "VendorInventory",
                row.Inventory.Id,
                now,
                cancellationToken);

            if (after is null)
            {
                // The predicate saw on-hand + delta below reserved (or below zero): RACE-11.
                throw new BusinessRuleException(ErrorCodes.StockCorrectionBelowReserved);
            }
        }

        if (request.LowStockThreshold is { } threshold)
        {
            var fresh = await offers.FindInventoryByOfferAsync(row.Offer.Id, cancellationToken)
                ?? throw new NotFoundException();
            fresh.SetThreshold(threshold, now);
            await offers.SaveChangesAsync(cancellationToken);
        }

        var updated = await offers.FindInventoryAsync(company.Id, row.Inventory.Id, cancellationToken)
            ?? throw new NotFoundException();

        return updated.ToDto();
    }

    private static InventoryTransactionType Type(string reason) => reason.ToLowerInvariant() switch
    {
        "received" => InventoryTransactionType.StockIn,
        "correction" => InventoryTransactionType.Correction,
        "customerreturn" => InventoryTransactionType.Return,
        _ => InventoryTransactionType.Adjustment,
    };
}

/// <summary>`PATCH /vendor/selling-status` (A-2/A-12).</summary>
public sealed record SetSellingStatusCommand(bool SellingPaused)
    : IRequirePermission, IRequest<SellingStatusDto>
{
    public string Permission => Permissions.VendorCatalogWrite;
}

public sealed class SetSellingStatusHandler(
    ICompanyStore companies,
    ICallerContextAccessor callerAccessor,
    TimeProvider clock) : IRequestHandler<SetSellingStatusCommand, SellingStatusDto>
{
    public async Task<SellingStatusDto> Handle(SetSellingStatusCommand request, CancellationToken cancellationToken)
    {
        var company = await OffersSupport.RequireSellerAsync(callerAccessor, companies, cancellationToken, false);

        // Pausing is allowed in either direction; resuming needs an approved company.
        if (callerAccessor.Caller is null)
        {
            throw new ForbiddenException();
        }

        company.SetSellingStatus(request.SellingPaused, clock.GetUtcNow());

        companies.AddAudit(AuditLog.Record(
            request.SellingPaused ? "company.selling.paused" : "company.selling.resumed",
            "Company",
            company.Id.ToString(),
            clock.GetUtcNow(),
            actorUserId: callerAccessor.Caller.UserId));

        await companies.SaveChangesAsync(cancellationToken);

        return new SellingStatusDto(
            company.SellingPaused,
            company.SellingPaused
                ? "Selling is paused. Shoppers no longer see this company's offers."
                : "Selling is active.");
    }
}
