using Attribute = SouqSmart.Domain.Entities.Attribute;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Catalog;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Features.Catalog;

/// <summary>
/// One place that turns a catalog row into the contract DTO. Every catalog route goes through
/// it, so the four list routes cannot drift from each other.
/// </summary>
public static class CatalogMapping
{
    /// <summary>OD-08: EGP only at launch. One constant, never a literal in a handler.</summary>
    public const string Currency = "EGP";

    public static MediaDto ToDto(this ProductMedia media) => new(
        media.Id,
        // No provider is configured (ADR-12), so there is no signed URL to hand out.
        Url: null,
        media.AltAr,
        media.AltEn,
        media.IsPrimary,
        media.SortOrder,
        Width: null,
        Height: null);

    public static BrandRefDto ToRef(this Brand brand) => new(brand.Id, brand.NameAr, brand.NameEn);

    public static CategoryRefDto ToRef(this Category category) =>
        new(category.Id, category.NameAr, category.NameEn, category.Slug);

    public static BrandDto ToDto(this Brand brand, IReadOnlyDictionary<Guid, int> productCounts) => new(
        brand.Id,
        brand.Slug,
        brand.NameAr,
        brand.NameEn,
        // No storage provider is configured (ADR-12), so there is no logo URL.
        LogoUrl: null,
        productCounts.TryGetValue(brand.Id, out var count) ? count : 0,
        brand.IsVerified);

    public static ProductCardDto ToCard(this CatalogProductRow row) => new(
        row.Product.Id,
        row.Product.Slug,
        row.Product.NameAr,
        row.Product.NameEn,
        row.Brand?.ToRef(),
        row.Category.ToRef(),
        row.PrimaryImage?.ToDto(),
        // An empty price means no eligible offer exists: nothing is invented, nothing is cached.
        PriceFrom: row.Offers is { } from ? new MoneyDto(from.PriceFrom, Currency) : null,
        PriceTo: row.Offers is { } to ? new MoneyDto(to.PriceTo, Currency) : null,
        Currency,
        InStock: row.Offers?.InStock ?? false,
        new RatingDto(row.Product.RatingAverage, row.Product.RatingCount),
        [],
        SellerCount: row.Offers?.SellerCount ?? 0);

    /// <summary>The cursor key of a row for the given sort. Must match the store's ordering.</summary>
    public static string SortKeyOf(CatalogProductRow row, string sort) => sort switch
    {
        // Round-trip format: truncating to milliseconds could skip a row that shares the second.
        "newest" or "relevance" => row.Product.PublishedAt?.UtcDateTime.ToString(
            "O", System.Globalization.CultureInfo.InvariantCulture) ?? "0",
        "rating" => $"{row.Product.RatingAverage.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{row.Product.RatingCount}",
        "name" => row.Product.NameEn,
        // The price key, or "none" for a product whose offers vanished; such rows sort last.
        "price_asc" or "price_desc" => row.Offers is { } offers
            ? offers.PriceFrom.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            : "none",
        _ => row.Product.Id.ToString("N"),
    };

    public static VariantDto ToDto(
        this ProductVariant variant,
        IReadOnlyDictionary<string, Attribute> attributes,
        IReadOnlyDictionary<string, (string Ar, string En)> labels,
        IReadOnlyList<MediaDto> media,
        VariantOfferSummary? offers = null)
    {
        var values = VariantAttributes.Parse(variant.Attributes);

        var projected = values
            .OrderBy(pair => attributes.TryGetValue(pair.Key, out var definition) ? definition.SortOrder : int.MaxValue)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair =>
            {
                labels.TryGetValue($"{pair.Key}\u001f{pair.Value}", out var label);

                return new VariantAttributeDto(
                    pair.Key,
                    pair.Value,
                    label.Ar ?? pair.Value,
                    label.En ?? pair.Value);
            })
            .ToArray();

        return new VariantDto(
            variant.Id,
            variant.Sku,
            variant.Barcode,
            variant.NameAr,
            variant.NameEn,
            projected,
            PriceFrom: offers is { } priced ? new MoneyDto(priced.PriceFrom, Currency) : null,
            AvailableQuantity: offers?.AvailableQuantity ?? 0,
            variant.IsDefault,
            media.ToArray());
    }
}

