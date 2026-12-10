using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// A company's price and terms for an existing variant (`seller_offers`, INV-13/INV-14). Price
/// changes are versioned by the audit trail, never deleted: archiving is terminal.
/// </summary>
public sealed class SellerOffer : AuditableEntity
{
    public const string Currency = "EGP";

    /// <summary>Upper bound of `numeric(18,2)`; the money rule of the contract.</summary>
    private const decimal MaximumPrice = 9_999_999_999_999_999.99m;

    private SellerOffer()
    {
    }

    public Guid ProductId { get; private set; }

    public Guid ProductVariantId { get; private set; }

    public Guid CompanyId { get; private set; }

    public decimal Price { get; private set; }

    public string CurrencyCode { get; private set; } = Currency;

    public decimal? CompareAtPrice { get; private set; }

    public int MinOrderQuantity { get; private set; } = 1;

    public int? MaxOrderQuantity { get; private set; }

    public int LeadTimeDays { get; private set; }

    public int? LeadTimeMaxDays { get; private set; }

    public OfferStatus Status { get; private set; } = OfferStatus.Draft;

    public Guid? CommissionRuleId { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public static SellerOffer Create(
        Guid productId,
        Guid productVariantId,
        Guid companyId,
        decimal price,
        decimal? compareAtPrice,
        int minOrderQuantity,
        int? maxOrderQuantity,
        int? leadTimeMinDays,
        int? leadTimeMaxDays,
        bool publish,
        DateTimeOffset now)
    {
        Validate(price, compareAtPrice, minOrderQuantity, maxOrderQuantity, leadTimeMinDays, leadTimeMaxDays);

        return new SellerOffer
        {
            ProductId = productId,
            ProductVariantId = productVariantId,
            CompanyId = companyId,
            Price = decimal.Round(price, 2, MidpointRounding.AwayFromZero),
            CompareAtPrice = compareAtPrice is { } compare
                ? decimal.Round(compare, 2, MidpointRounding.AwayFromZero)
                : null,
            MinOrderQuantity = minOrderQuantity,
            MaxOrderQuantity = maxOrderQuantity,
            LeadTimeDays = leadTimeMinDays ?? 0,
            LeadTimeMaxDays = leadTimeMaxDays,
            Status = publish ? OfferStatus.Active : OfferStatus.Draft,
            CreatedAt = now,
        };
    }

    public bool IsPurchasable => Status == OfferStatus.Active && ArchivedAt is null;

    public void Update(
        decimal? price,
        decimal? compareAtPrice,
        int? minOrderQuantity,
        int? maxOrderQuantity,
        int? leadTimeMinDays,
        int? leadTimeMaxDays,
        string? status,
        DateTimeOffset now)
    {
        if (ArchivedAt is not null)
        {
            // An archived offer is history: the contract allows no edit at all.
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        var nextPrice = price ?? Price;
        var nextCompare = compareAtPrice ?? CompareAtPrice;
        var nextMin = minOrderQuantity ?? MinOrderQuantity;
        var nextMax = maxOrderQuantity ?? MaxOrderQuantity;

        Validate(nextPrice, nextCompare, nextMin, nextMax, leadTimeMinDays, leadTimeMaxDays);

        if (status is not null)
        {
            ApplyStatus(status);
        }

        Price = decimal.Round(nextPrice, 2, MidpointRounding.AwayFromZero);
        CompareAtPrice = nextCompare is { } compare
            ? decimal.Round(compare, 2, MidpointRounding.AwayFromZero)
            : null;
        MinOrderQuantity = nextMin;
        MaxOrderQuantity = nextMax;

        if (leadTimeMinDays is not null)
        {
            LeadTimeDays = leadTimeMinDays.Value;
        }

        if (leadTimeMaxDays is not null)
        {
            LeadTimeMaxDays = leadTimeMaxDays;
        }

        MarkUpdated(now);
    }

    public void Activate(DateTimeOffset now)
    {
        if (Status != OfferStatus.Draft && Status != OfferStatus.Inactive)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = OfferStatus.Active;
        MarkUpdated(now);
    }

    public void Deactivate(DateTimeOffset now)
    {
        if (Status != OfferStatus.Active)
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = OfferStatus.Inactive;
        MarkUpdated(now);
    }

    /// <summary>Archive is terminal and keeps the row: the ledger and order history point at it.</summary>
    public void Archive(DateTimeOffset now)
    {
        if (ArchivedAt is not null)
        {
            return;
        }

        Status = OfferStatus.Archived;
        ArchivedAt = now;
        MarkUpdated(now);
    }

    private void ApplyStatus(string status)
    {
        var parsed = Enum.TryParse<OfferStatus>(status, true, out var value)
            ? value
            : throw new BusinessRuleException(ErrorCodes.ValidationError);

        switch (parsed)
        {
            case OfferStatus.Active when Status is OfferStatus.Draft or OfferStatus.Inactive:
                Status = OfferStatus.Active;
                break;
            case OfferStatus.Inactive when Status == OfferStatus.Active:
                Status = OfferStatus.Inactive;
                break;
            default:
                throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }
    }

    private static void Validate(
        decimal price,
        decimal? compareAtPrice,
        int minOrderQuantity,
        int? maxOrderQuantity,
        int? leadTimeMinDays,
        int? leadTimeMaxDays)
    {
        if (price <= 0 || price > MaximumPrice
            || (compareAtPrice is { } compare && (compare <= price || compare > MaximumPrice))
            || minOrderQuantity < 1
            || (maxOrderQuantity is { } max && max < minOrderQuantity)
            || (leadTimeMinDays is < 0)
            || (leadTimeMaxDays is { } maxDays && (maxDays < 0 || maxDays < (leadTimeMinDays ?? 0))))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }
    }
}
