using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Features.Catalog.Offers;

/// <summary>`MoneyDto` of the contract: a fixed-precision amount and its currency (EGP).</summary>
public sealed record MoneyDto(decimal Amount, string Currency);

public sealed record VendorOfferDto(
    Guid Id,
    Guid ProductId,
    Guid VariantId,
    string Sku,
    string Status,
    MoneyDto Price,
    MoneyDto? CompareAtPrice,
    int MinOrderQuantity,
    int? MaxOrderQuantity,
    int AvailableQuantity,
    int ReservedQuantity,
    int? LowStockThreshold,
    DeliveryEstimateDto? DeliveryEstimateDays,
    DateTimeOffset UpdatedAt);

public sealed record DeliveryEstimateDto(int Min, int Max);

public sealed record InventoryRowDto(
    Guid Id,
    Guid OfferId,
    Guid ProductId,
    Guid VariantId,
    string Sku,
    string ProductNameEn,
    int QuantityOnHand,
    int QuantityReserved,
    int Available,
    int LowStockThreshold,
    string Version,
    DateTimeOffset UpdatedAt);

/// <summary>A public offer: what a shopper may buy, from whom, and at which price.</summary>
public sealed record PublicOfferDto(
    Guid Id,
    Guid VariantId,
    string Sku,
    string CompanyNameEn,
    string CompanySlug,
    MoneyDto Price,
    MoneyDto? CompareAtPrice,
    int MinOrderQuantity,
    int? MaxOrderQuantity,
    int AvailableQuantity,
    DeliveryEstimateDto? DeliveryEstimateDays);

public sealed record SellingStatusDto(bool SellingPaused, string Message);

public sealed record StockAlertDto(Guid Id, Guid OfferId, string Status);

public sealed record ArchiveOfferResult(Guid OfferId, string Status);

internal static class OffersMapping
{
    public static VendorOfferDto ToVendorDto(this OfferRow row)
    {
        var available = row.Inventory.QuantityOnHand - row.Inventory.QuantityReserved;

        return new VendorOfferDto(
            row.Offer.Id,
            row.Offer.ProductId,
            row.Offer.ProductVariantId,
            row.Variant.Sku,
            row.Offer.Status.ToString(),
            new MoneyDto(row.Offer.Price, SellerOffer.Currency),
            row.Offer.CompareAtPrice is { } compare ? new MoneyDto(compare, SellerOffer.Currency) : null,
            row.Offer.MinOrderQuantity,
            row.Offer.MaxOrderQuantity,
            available,
            row.Inventory.QuantityReserved,
            row.Inventory.LowStockThreshold,
            row.Offer.LeadTimeMaxDays is { } max && max > 0
                ? new DeliveryEstimateDto(row.Offer.LeadTimeDays, max)
                : row.Offer.LeadTimeDays > 0
                    ? new DeliveryEstimateDto(row.Offer.LeadTimeDays, row.Offer.LeadTimeDays)
                    : null,
            row.Offer.UpdatedAt ?? row.Offer.CreatedAt);
    }

    public static InventoryRowDto ToDto(this InventoryRow row) => new(
        row.Inventory.Id,
        row.Offer.Id,
        row.Offer.ProductId,
        row.Inventory.ProductVariantId,
        row.Variant.Sku,
        row.Product.NameEn,
        row.Inventory.QuantityOnHand,
        row.Inventory.QuantityReserved,
        row.Inventory.QuantityOnHand - row.Inventory.QuantityReserved,
        row.Inventory.LowStockThreshold,
        row.Inventory.Version.ToString(System.Globalization.CultureInfo.InvariantCulture),
        row.Inventory.UpdatedAt ?? row.Inventory.CreatedAt);

    public static PublicOfferDto ToPublicDto(this PublicOfferRow row) => new(
        row.Offer.Id,
        row.Offer.ProductVariantId,
        row.Variant.Sku,
        row.Company.DisplayNameEn,
        row.Company.Slug,
        new MoneyDto(row.Offer.Price, SellerOffer.Currency),
        row.Offer.CompareAtPrice is { } compare ? new MoneyDto(compare, SellerOffer.Currency) : null,
        row.Offer.MinOrderQuantity,
        row.Offer.MaxOrderQuantity,
        row.Inventory.QuantityOnHand - row.Inventory.QuantityReserved,
        row.Offer.LeadTimeMaxDays is { } max && max > 0
            ? new DeliveryEstimateDto(row.Offer.LeadTimeDays, max)
            : row.Offer.LeadTimeDays > 0
                ? new DeliveryEstimateDto(row.Offer.LeadTimeDays, row.Offer.LeadTimeDays)
                : null);
}
