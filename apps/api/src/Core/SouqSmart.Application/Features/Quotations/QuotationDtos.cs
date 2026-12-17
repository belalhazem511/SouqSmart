using System.Text.Json;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Features.Quotations;

public sealed record QuotationMoneyDto(decimal Amount, string Currency);

public sealed record QuotationAddressInput(
    string GovernorateId,
    string CityId,
    string Line1,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Notes);

public sealed record QuotationBudgetInput(decimal? Min, decimal? Max);

public sealed record QuotationContactInput(string? Phone, string? Email);

public sealed record QuotationItemInput(
    string DescriptionAr,
    string DescriptionEn,
    Guid? CategoryId,
    int Quantity,
    string? Notes,
    Guid? ProductVariantId = null);

public sealed record QuotationRoomInput(
    Guid RoomTypeId,
    string? NameAr,
    string? NameEn,
    IReadOnlyList<QuotationItemInput> Items);

public sealed record QuotationOfferItemInput(
    Guid? QuotationItemId,
    decimal UnitPrice,
    int Quantity,
    string? Brand,
    string? DescriptionAr,
    string? DescriptionEn,
    string? Notes,
    Guid? ProductVariantId = null,
    int? WarrantyMonths = null);

public sealed record QuotationPropertyTypeDto(Guid Id, string Code, string NameAr, string NameEn, string? IconUrl, int SortOrder);

public sealed record QuotationRoomTypeDto(
    Guid Id,
    string Code,
    string NameAr,
    string NameEn,
    string? IconUrl,
    int SortOrder,
    IReadOnlyList<object> DefaultCategories);

public sealed record QuotationSummaryDto(
    Guid Id,
    string Reference,
    string Status,
    string PropertyType,
    string City,
    int RoomCount,
    int ItemCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    int OfferCount,
    Guid? AcceptedOfferId,
    Guid? ConvertedOrderId);

public sealed record QuotationRoomItemDto(
    Guid Id,
    Guid? ProductVariantId,
    Guid? CategoryId,
    string DescriptionAr,
    string DescriptionEn,
    int Quantity,
    string? Notes);

public sealed record QuotationRoomDto(
    Guid Id,
    Guid RoomTypeId,
    string RoomTypeCode,
    string RoomTypeNameAr,
    string RoomTypeNameEn,
    string? LabelAr,
    string? LabelEn,
    int Quantity,
    string? Notes,
    IReadOnlyList<QuotationRoomItemDto> Items);

public sealed record QuotationCompanyDto(Guid Id, string Slug, string DisplayNameAr, string DisplayNameEn);

public sealed record QuotationOfferItemDto(
    Guid Id,
    Guid? QuotationItemId,
    Guid? ProductVariantId,
    string DescriptionAr,
    string DescriptionEn,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    int? WarrantyMonths);

public sealed record QuotationOfferSummaryDto(
    Guid Id,
    QuotationCompanyDto Company,
    int Version,
    string Status,
    QuotationMoneyDto Total,
    DateTimeOffset ValidUntil,
    DateTimeOffset? SubmittedAt,
    bool IsLatest);

public sealed record QuotationOfferDetailDto(
    Guid Id,
    QuotationCompanyDto Company,
    int Version,
    string Status,
    QuotationMoneyDto Total,
    DateTimeOffset ValidUntil,
    DateTimeOffset? SubmittedAt,
    bool IsLatest,
    IReadOnlyList<QuotationOfferItemDto> Items,
    decimal Subtotal,
    decimal? Tax,
    decimal? Discount,
    decimal? Shipping,
    string? NotesAr,
    string? NotesEn,
    int? DeliveryDays,
    bool? InstallationIncluded,
    bool PdfAvailable);

public sealed record QuotationDetailDto(
    QuotationSummaryDto Summary,
    QuotationPropertyTypeDto PropertyType,
    JsonElement Address,
    IReadOnlyList<QuotationRoomDto> Rooms,
    IReadOnlyList<QuotationOfferSummaryDto> Offers,
    int RecipientCount,
    string? Description,
    DateOnly? PreferredStartDate,
    QuotationBudgetDto? BudgetRange,
    QuotationContactDto? PreferredContact,
    bool CanEdit,
    bool CanSubmit,
    bool CanCancel,
    bool CanAccept);

public sealed record QuotationBudgetDto(decimal? Min, decimal? Max);

public sealed record QuotationContactDto(string? Phone, string? Email);

public sealed record VendorOfferSummaryDto(Guid Id, int Version, string Status, QuotationMoneyDto Total);

public sealed record VendorQuotationSummaryDto(
    Guid Id,
    string Reference,
    string Status,
    string PropertyType,
    string City,
    int RoomCount,
    int ItemCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    VendorOfferSummaryDto? MyOffer,
    bool CanSubmitOffer);

public sealed record VendorQuotationAddressDto(string City, string Governorate, string Area);

public sealed record VendorQuotationDetailDto(
    VendorQuotationSummaryDto Request,
    VendorQuotationAddressDto Address,
    IReadOnlyList<QuotationRoomDto> Rooms,
    IReadOnlyList<QuotationOfferDetailDto> MyOffers,
    IReadOnlyList<string> AllowedActions);

public sealed record ComparisonCellDto(Guid OfferId, bool Included, decimal? UnitPrice, decimal? LineTotal, string? Brand);

public sealed record ComparisonMatrixRowDto(
    Guid QuotationItemId,
    string DescriptionAr,
    string DescriptionEn,
    int Quantity,
    IReadOnlyList<ComparisonCellDto> Cells);

public sealed record OfferComparisonDto(
    IReadOnlyList<QuotationOfferDetailDto> Offers,
    IReadOnlyList<ComparisonMatrixRowDto> Matrix,
    Guid? CheapestOfferId,
    Guid? FastestOfferId,
    Guid? BestValueOfferId);

public sealed record AcceptOfferResultDto(
    Guid QuotationRequestId,
    Guid AcceptedOfferId,
    Guid OrderId,
    string OrderNumber,
    string Status,
    Guid PaymentGroupId,
    decimal GrandTotal);

public sealed record QuotationPdfLinkDto(string Url, DateTimeOffset ExpiresAt, string FileName, long SizeBytes);

/// <summary>ETag format for quotation drafts and offers: `W/"&lt;version number&gt;"`.</summary>
public static class QuotationEtag
{
    public static string Format(uint version) => "W/\"" + version + "\"";

    public static bool Matches(string? header, uint version)
    {
        if (string.IsNullOrWhiteSpace(header)) return false;
        var value = header.Trim();
        if (value.StartsWith("W/", StringComparison.Ordinal)) value = value[2..];
        value = value.Trim('"');
        return value == version.ToString();
    }
}

internal static class QuotationMapping
{
    public static string RequestStatus(QuotationRequest request) => request.Status.ToString();

    public static QuotationSummaryDto ToSummary(
        QuotationRequest request,
        string propertyType,
        int roomCount,
        int itemCount,
        int offerCount) =>
        new(
            request.Id,
            request.RequestNumber,
            request.Status.ToString(),
            propertyType,
            request.City,
            roomCount,
            itemCount,
            request.CreatedAt,
            request.ExpiresAt,
            offerCount,
            request.AcceptedOfferId,
            request.ConvertedOrderId);

    public static QuotationCompanyDto ToCompany(Company? company, Guid id) =>
        company is null
            ? new QuotationCompanyDto(id, string.Empty, string.Empty, string.Empty)
            : new QuotationCompanyDto(company.Id, company.Slug, company.DisplayNameAr, company.DisplayNameEn);

    public static QuotationOfferSummaryDto ToOfferSummary(
        QuotationOffer offer,
        QuotationCompanyDto company,
        bool isLatest) =>
        new(
            offer.Id,
            company,
            offer.Version,
            offer.Status.ToString(),
            new QuotationMoneyDto(offer.TotalAmount, offer.Currency),
            offer.ValidUntil,
            offer.SubmittedAt,
            isLatest);

    public static QuotationOfferDetailDto ToOfferDetail(
        QuotationOffer offer,
        QuotationCompanyDto company,
        bool isLatest,
        IReadOnlyList<QuotationOfferItem> items) =>
        new(
            offer.Id,
            company,
            offer.Version,
            offer.Status.ToString(),
            new QuotationMoneyDto(offer.TotalAmount, offer.Currency),
            offer.ValidUntil,
            offer.SubmittedAt,
            isLatest,
            items.Select(item => new QuotationOfferItemDto(
                item.Id,
                item.QuotationItemId,
                item.ProductVariantId,
                item.DescriptionAr,
                item.DescriptionEn,
                item.UnitPrice,
                item.Quantity,
                item.LineTotal,
                item.WarrantyMonths)).ToArray(),
            offer.Subtotal,
            offer.TaxTotal == 0m ? null : offer.TaxTotal,
            offer.DiscountTotal == 0m ? null : offer.DiscountTotal,
            offer.ShippingTotal == 0m ? null : offer.ShippingTotal,
            offer.TermsAr,
            offer.TermsEn,
            offer.DeliveryDays,
            offer.InstallationIncluded,
            offer.Status != QuotationOfferStatus.Draft);

    public static QuotationPropertyTypeDto ToPropertyType(PropertyType type) =>
        new(type.Id, type.Slug, type.NameAr, type.NameEn, null, type.SortOrder);

    public static QuotationRoomTypeDto ToRoomType(RoomType type) =>
        new(type.Id, type.Slug, type.NameAr, type.NameEn, null, type.SortOrder, []);

    public static JsonElement ParseAddress(string snapshot)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(snapshot) ? "{}" : snapshot);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var fallback = JsonDocument.Parse("{}");
            return fallback.RootElement.Clone();
        }
    }

    /// <summary>The vendor-facing area only: city and governorate, never the street snapshot (A-5).</summary>
    public static VendorQuotationAddressDto ToVendorAddress(QuotationRequest request) =>
        new(request.City, request.Governorate, request.City);
}
