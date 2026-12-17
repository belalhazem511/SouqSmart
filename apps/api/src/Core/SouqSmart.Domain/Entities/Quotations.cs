using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>A curated property type (apartment, villa, office). Public read of active rows only.</summary>
public sealed class PropertyType : AuditableEntity
{
    private PropertyType() { }

    public string Slug { get; private set; } = string.Empty;
    public string NameAr { get; private set; } = string.Empty;
    public string NameEn { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public int SortOrder { get; private set; }

    public static PropertyType Create(string slug, string nameAr, string nameEn, int sortOrder, DateTimeOffset now, bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(nameAr) || string.IsNullOrWhiteSpace(nameEn))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new PropertyType
        {
            Slug = slug.Trim(),
            NameAr = nameAr.Trim(),
            NameEn = nameEn.Trim(),
            IsActive = isActive,
            SortOrder = sortOrder,
            CreatedAt = now,
        };
    }
}

/// <summary>A curated room type (kitchen, bathroom, majlis). Public read of active rows only.</summary>
public sealed class RoomType : AuditableEntity
{
    private RoomType() { }

    public string Slug { get; private set; } = string.Empty;
    public string NameAr { get; private set; } = string.Empty;
    public string NameEn { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public int SortOrder { get; private set; }

    public static RoomType Create(string slug, string nameAr, string nameEn, int sortOrder, DateTimeOffset now, bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(nameAr) || string.IsNullOrWhiteSpace(nameEn))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new RoomType
        {
            Slug = slug.Trim(),
            NameAr = nameAr.Trim(),
            NameEn = nameEn.Trim(),
            IsActive = isActive,
            SortOrder = sortOrder,
            CreatedAt = now,
        };
    }
}

/// <summary>
/// A customer's quotation request. Only `Draft` is editable; after submit the address snapshot is
/// frozen (INV-38). `AcceptedOfferId` and `ConvertedOrderId` are one-to-one by unique index (INV-52,
/// INV-53), and the request is converted at most once.
/// </summary>
public sealed class QuotationRequest : AuditableEntity
{
    private QuotationRequest() { }

    public string RequestNumber { get; private set; } = string.Empty;
    public Guid CustomerUserId { get; private set; }
    public Guid? BusinessProfileId { get; private set; }
    public Guid PropertyTypeId { get; private set; }
    public string Governorate { get; private set; } = string.Empty;
    public string City { get; private set; } = string.Empty;
    public string AddressSnapshot { get; private set; } = "{}";
    public string? Description { get; private set; }
    public DateOnly? PreferredStartDate { get; private set; }
    public decimal? BudgetMin { get; private set; }
    public decimal? BudgetMax { get; private set; }
    public string? PreferredContactPhone { get; private set; }
    public string? PreferredContactEmail { get; private set; }
    public QuotationRequestStatus Status { get; private set; } = QuotationRequestStatus.Draft;
    public DateTimeOffset ExpiresAt { get; private set; }
    public Guid? AcceptedOfferId { get; private set; }
    public Guid? ConvertedOrderId { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public uint Version { get; private set; }

    public bool IsEditable => Status == QuotationRequestStatus.Draft;

    public static QuotationRequest CreateDraft(
        string requestNumber,
        Guid customerUserId,
        Guid? businessProfileId,
        Guid propertyTypeId,
        string governorate,
        string city,
        string addressSnapshot,
        string? description,
        DateOnly? preferredStartDate,
        decimal? budgetMin,
        decimal? budgetMax,
        string? preferredContactPhone,
        string? preferredContactEmail,
        DateTimeOffset expiresAt,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(requestNumber) || customerUserId == Guid.Empty || propertyTypeId == Guid.Empty
            || string.IsNullOrWhiteSpace(governorate) || string.IsNullOrWhiteSpace(city)
            || string.IsNullOrWhiteSpace(addressSnapshot))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (budgetMin is < 0m || budgetMax is < 0m || (budgetMin is { } min && budgetMax is { } max && max < min))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new QuotationRequest
        {
            RequestNumber = requestNumber,
            CustomerUserId = customerUserId,
            BusinessProfileId = businessProfileId,
            PropertyTypeId = propertyTypeId,
            Governorate = governorate.Trim(),
            City = city.Trim(),
            AddressSnapshot = addressSnapshot,
            Description = description,
            PreferredStartDate = preferredStartDate,
            BudgetMin = budgetMin,
            BudgetMax = budgetMax,
            PreferredContactPhone = preferredContactPhone,
            PreferredContactEmail = preferredContactEmail,
            ExpiresAt = expiresAt,
            CreatedAt = now,
        };
    }

    /// <summary>Edit an eligible draft. After submit the row is frozen (a new request is the path).</summary>
    public void UpdateDraft(
        Guid propertyTypeId,
        string governorate,
        string city,
        string addressSnapshot,
        string? description,
        DateOnly? preferredStartDate,
        decimal? budgetMin,
        decimal? budgetMax,
        string? preferredContactPhone,
        string? preferredContactEmail,
        DateTimeOffset now)
    {
        if (!IsEditable) throw new BusinessRuleException(ErrorCodes.QuotationNotDraft);
        if (propertyTypeId == Guid.Empty || string.IsNullOrWhiteSpace(governorate) || string.IsNullOrWhiteSpace(city)
            || string.IsNullOrWhiteSpace(addressSnapshot))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (budgetMin is < 0m || budgetMax is < 0m || (budgetMin is { } min && budgetMax is { } max && max < min))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        PropertyTypeId = propertyTypeId;
        Governorate = governorate.Trim();
        City = city.Trim();
        AddressSnapshot = addressSnapshot;
        Description = description;
        PreferredStartDate = preferredStartDate;
        BudgetMin = budgetMin;
        BudgetMax = budgetMax;
        PreferredContactPhone = preferredContactPhone;
        PreferredContactEmail = preferredContactEmail;
        MarkUpdated(now);
    }

    /// <summary>`Draft → Submitted`; sets `ExpiresAt` (RACE-07 re-reads it under the row lock).</summary>
    public void Submit(DateTimeOffset expiresAt, DateTimeOffset now)
    {
        if (Status != QuotationRequestStatus.Draft) throw new BusinessRuleException(ErrorCodes.QuotationNotDraft);
        if (expiresAt <= now) throw new BusinessRuleException(ErrorCodes.ValidationError);

        Status = QuotationRequestStatus.Submitted;
        ExpiresAt = expiresAt;
        SubmittedAt = now;
        MarkUpdated(now);
    }

    /// <summary>`Submitted → Open` after the assignment step created at least one recipient row.</summary>
    public void Open(DateTimeOffset now)
    {
        if (Status != QuotationRequestStatus.Submitted) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = QuotationRequestStatus.Open;
        MarkUpdated(now);
    }

    public void MarkOffersReceived(DateTimeOffset now)
    {
        if (Status == QuotationRequestStatus.OffersReceived) return;
        if (Status != QuotationRequestStatus.Open) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = QuotationRequestStatus.OffersReceived;
        MarkUpdated(now);
    }

    /// <summary>`Open/OffersReceived → Converted` with the accepted offer and the one converted order.</summary>
    public void Convert(Guid acceptedOfferId, Guid convertedOrderId, DateTimeOffset now)
    {
        if (Status is not (QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived))
        {
            throw new BusinessRuleException(
                AcceptedOfferId is not null ? ErrorCodes.OfferAlreadyAccepted : ErrorCodes.IllegalStateTransition);
        }

        if (AcceptedOfferId is not null || ConvertedOrderId is not null)
        {
            throw new BusinessRuleException(ErrorCodes.OfferAlreadyAccepted);
        }

        Status = QuotationRequestStatus.Converted;
        AcceptedOfferId = acceptedOfferId;
        ConvertedOrderId = convertedOrderId;
        ClosedAt = now;
        MarkUpdated(now);
    }

    /// <summary>`Draft/Submitted/Open/OffersReceived → Cancelled`. A converted request is never cancelled.</summary>
    public void Cancel(DateTimeOffset now)
    {
        if (Status == QuotationRequestStatus.Cancelled) return;
        if (Status is not (QuotationRequestStatus.Draft or QuotationRequestStatus.Submitted
            or QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = QuotationRequestStatus.Cancelled;
        ClosedAt = now;
        MarkUpdated(now);
    }

    /// <summary>`Submitted/Open/OffersReceived → Expired` past `ExpiresAt` (RACE-07).</summary>
    public void Expire(DateTimeOffset now)
    {
        if (Status is not (QuotationRequestStatus.Submitted or QuotationRequestStatus.Open
            or QuotationRequestStatus.OffersReceived))
        {
            return;
        }

        if (now <= ExpiresAt) return;

        Status = QuotationRequestStatus.Expired;
        ClosedAt = now;
        MarkUpdated(now);
    }

    public void Close(DateTimeOffset now)
    {
        if (Status is not (QuotationRequestStatus.Open or QuotationRequestStatus.OffersReceived))
        {
            throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        }

        Status = QuotationRequestStatus.Closed;
        ClosedAt = now;
        MarkUpdated(now);
    }
}

public sealed class QuotationRoom : AuditableEntity
{
    private QuotationRoom() { }

    public Guid QuotationRequestId { get; private set; }
    public Guid RoomTypeId { get; private set; }
    public string? LabelAr { get; private set; }
    public string? LabelEn { get; private set; }
    public int Quantity { get; private set; } = 1;
    public string? Notes { get; private set; }

    public static QuotationRoom Create(
        Guid quotationRequestId,
        Guid roomTypeId,
        string? labelAr,
        string? labelEn,
        int quantity,
        string? notes,
        DateTimeOffset now)
    {
        if (quotationRequestId == Guid.Empty || roomTypeId == Guid.Empty || quantity < 1)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new QuotationRoom
        {
            QuotationRequestId = quotationRequestId,
            RoomTypeId = roomTypeId,
            LabelAr = labelAr,
            LabelEn = labelEn,
            Quantity = quantity,
            Notes = notes,
            CreatedAt = now,
        };
    }
}

/// <summary>A requested line: an exact variant or a category, and at least one of the two.</summary>
public sealed class QuotationItem : AuditableEntity
{
    private QuotationItem() { }

    public Guid QuotationRoomId { get; private set; }
    public Guid? ProductVariantId { get; private set; }
    public Guid? CategoryId { get; private set; }
    public Guid? PreferredBrandId { get; private set; }
    public string DescriptionAr { get; private set; } = string.Empty;
    public string DescriptionEn { get; private set; } = string.Empty;
    public int Quantity { get; private set; } = 1;
    public string? Notes { get; private set; }

    public static QuotationItem Create(
        Guid quotationRoomId,
        Guid? productVariantId,
        Guid? categoryId,
        Guid? preferredBrandId,
        string descriptionAr,
        string descriptionEn,
        int quantity,
        string? notes,
        DateTimeOffset now)
    {
        if (quotationRoomId == Guid.Empty || quantity < 1
            || string.IsNullOrWhiteSpace(descriptionAr) || string.IsNullOrWhiteSpace(descriptionEn))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (productVariantId is null && categoryId is null)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new QuotationItem
        {
            QuotationRoomId = quotationRoomId,
            ProductVariantId = productVariantId,
            CategoryId = categoryId,
            PreferredBrandId = preferredBrandId,
            DescriptionAr = descriptionAr.Trim(),
            DescriptionEn = descriptionEn.Trim(),
            Quantity = quantity,
            Notes = notes,
            CreatedAt = now,
        };
    }
}

/// <summary>The authorization boundary for vendor quotation access (INV-50). One row per (request, company).</summary>
public sealed class QuotationRecipient : AuditableEntity
{
    private QuotationRecipient() { }

    public Guid QuotationRequestId { get; private set; }
    public Guid CompanyId { get; private set; }
    public QuotationRecipientStatus Status { get; private set; } = QuotationRecipientStatus.Invited;
    public DateTimeOffset InvitedAt { get; private set; }
    public DateTimeOffset? RespondedAt { get; private set; }

    public static QuotationRecipient Invite(Guid quotationRequestId, Guid companyId, DateTimeOffset now)
    {
        if (quotationRequestId == Guid.Empty || companyId == Guid.Empty)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new QuotationRecipient
        {
            QuotationRequestId = quotationRequestId,
            CompanyId = companyId,
            InvitedAt = now,
            CreatedAt = now,
        };
    }

    public void MarkViewed(DateTimeOffset now)
    {
        if (Status == QuotationRecipientStatus.Invited)
        {
            Status = QuotationRecipientStatus.Viewed;
            RespondedAt ??= now;
            MarkUpdated(now);
        }
    }

    public void MarkOfferSubmitted(DateTimeOffset now)
    {
        if (Status == QuotationRecipientStatus.OfferSubmitted) return;
        Status = QuotationRecipientStatus.OfferSubmitted;
        RespondedAt = now;
        MarkUpdated(now);
    }
}

/// <summary>
/// One company's priced offer for a request. A sent version is immutable: a revision supersedes it
/// and inserts version n+1 (INV-51). The partial unique index `(quotation_request_id) WHERE
/// status = 'Accepted'` is the final guard for one accepted offer per request (INV-52).
/// </summary>
public sealed class QuotationOffer : AuditableEntity
{
    private QuotationOffer() { }

    public Guid QuotationRequestId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid RecipientId { get; private set; }
    public int Version { get; private set; } = 1;
    public QuotationOfferStatus Status { get; private set; } = QuotationOfferStatus.Draft;
    public decimal Subtotal { get; private set; }
    public decimal DiscountTotal { get; private set; }
    public decimal TaxTotal { get; private set; }
    public decimal ShippingTotal { get; private set; }
    public decimal TotalAmount { get; private set; }
    public string Currency { get; private set; } = "EGP";
    public DateTimeOffset ValidUntil { get; private set; }
    public string? TermsAr { get; private set; }
    public string? TermsEn { get; private set; }
    public int? DeliveryDays { get; private set; }
    public bool? InstallationIncluded { get; private set; }
    public Guid? PdfFileId { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public uint VersionToken { get; private set; }

    public bool IsDraft => Status == QuotationOfferStatus.Draft;
    public bool IsAcceptable => Status is QuotationOfferStatus.Submitted or QuotationOfferStatus.Viewed;

    public static QuotationOffer CreateDraft(
        Guid quotationRequestId,
        Guid companyId,
        Guid recipientId,
        int version,
        DateTimeOffset validUntil,
        string currency,
        DateTimeOffset now)
    {
        if (quotationRequestId == Guid.Empty || companyId == Guid.Empty || recipientId == Guid.Empty || version < 1)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new QuotationOffer
        {
            QuotationRequestId = quotationRequestId,
            CompanyId = companyId,
            RecipientId = recipientId,
            Version = version,
            ValidUntil = validUntil,
            Currency = currency,
            CreatedAt = now,
        };
    }

    /// <summary>Draft edit only: a sent version is never rewritten (INV-51/INV-54).</summary>
    public void UpdateDraft(
        DateTimeOffset validUntil,
        decimal discountTotal,
        decimal shippingTotal,
        string? termsAr,
        string? termsEn,
        int? deliveryDays,
        bool? installationIncluded,
        DateTimeOffset now)
    {
        if (!IsDraft) throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);

        ValidUntil = validUntil;
        DiscountTotal = discountTotal;
        ShippingTotal = shippingTotal;
        TermsAr = termsAr;
        TermsEn = termsEn;
        DeliveryDays = deliveryDays;
        InstallationIncluded = installationIncluded;
        Recalculate();
        MarkUpdated(now);
    }

    /// <summary>Totals are server-side: lines − discount + shipping (tax stays 0 until OD-04).</summary>
    public void SetLineTotal(decimal subtotal, decimal discountTotal, decimal shippingTotal, decimal taxTotal, DateTimeOffset now)
    {
        if (!IsDraft) throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
        if (subtotal < 0m || discountTotal < 0m || shippingTotal < 0m || taxTotal < 0m)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        Subtotal = Math.Round(subtotal, 2, MidpointRounding.AwayFromZero);
        DiscountTotal = Math.Round(Math.Min(discountTotal, subtotal), 2, MidpointRounding.AwayFromZero);
        ShippingTotal = Math.Round(shippingTotal, 2, MidpointRounding.AwayFromZero);
        TaxTotal = Math.Round(taxTotal, 2, MidpointRounding.AwayFromZero);
        Recalculate();
        MarkUpdated(now);
    }

    public void Submit(DateTimeOffset now)
    {
        if (Status != QuotationOfferStatus.Draft) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        if (ValidUntil <= now) throw new BusinessRuleException(ErrorCodes.OfferValidityElapsed);
        if (Subtotal < 0m || TotalAmount < 0m) throw new BusinessRuleException(ErrorCodes.ValidationError);

        Status = QuotationOfferStatus.Submitted;
        SubmittedAt = now;
        MarkUpdated(now);
    }

    /// <summary>`Submitted → Viewed` (idempotent: `Viewed → Viewed`); never run from a `GET`.</summary>
    public void MarkViewed(DateTimeOffset now)
    {
        if (Status == QuotationOfferStatus.Viewed) return;
        if (Status != QuotationOfferStatus.Submitted) throw new BusinessRuleException(ErrorCodes.IllegalStateTransition);
        Status = QuotationOfferStatus.Viewed;
        MarkUpdated(now);
    }

    public void Accept(DateTimeOffset now)
    {
        if (!IsAcceptable) throw new BusinessRuleException(ErrorCodes.OfferAlreadyAccepted);
        Status = QuotationOfferStatus.Accepted;
        DecidedAt = now;
        MarkUpdated(now);
    }

    public void Decline(DateTimeOffset now)
    {
        if (!IsAcceptable) throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
        Status = QuotationOfferStatus.Declined;
        DecidedAt = now;
        MarkUpdated(now);
    }

    public void Withdraw(DateTimeOffset now)
    {
        if (!IsAcceptable) throw new BusinessRuleException(ErrorCodes.OfferAlreadyDecided);
        Status = QuotationOfferStatus.Withdrawn;
        DecidedAt = now;
        MarkUpdated(now);
    }

    public void Expire(DateTimeOffset now)
    {
        if (!IsAcceptable) return;
        if (now <= ValidUntil) return;
        Status = QuotationOfferStatus.Expired;
        DecidedAt = now;
        MarkUpdated(now);
    }

    public void Supersede(DateTimeOffset now)
    {
        if (!IsAcceptable) return;
        Status = QuotationOfferStatus.Superseded;
        DecidedAt = now;
        MarkUpdated(now);
    }

    private void Recalculate()
    {
        Subtotal = Math.Round(Subtotal, 2, MidpointRounding.AwayFromZero);
        DiscountTotal = Math.Round(DiscountTotal, 2, MidpointRounding.AwayFromZero);
        ShippingTotal = Math.Round(ShippingTotal, 2, MidpointRounding.AwayFromZero);
        TaxTotal = Math.Round(TaxTotal, 2, MidpointRounding.AwayFromZero);
        TotalAmount = Math.Round(Math.Max(0m, Subtotal - DiscountTotal) + TaxTotal + ShippingTotal, 2, MidpointRounding.AwayFromZero);
    }
}

/// <summary>An offer line. Immutable once created; an accepted item is the order snapshot source.</summary>
public sealed class QuotationOfferItem : AuditableEntity
{
    private QuotationOfferItem() { }

    public Guid QuotationOfferId { get; private set; }
    public Guid? QuotationItemId { get; private set; }
    public Guid? ProductVariantId { get; private set; }
    public string DescriptionAr { get; private set; } = string.Empty;
    public string DescriptionEn { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal { get; private set; }
    public int? WarrantyMonths { get; private set; }

    public static QuotationOfferItem Create(
        Guid quotationOfferId,
        Guid? quotationItemId,
        Guid? productVariantId,
        string descriptionAr,
        string descriptionEn,
        int quantity,
        decimal unitPrice,
        int? warrantyMonths,
        DateTimeOffset now)
    {
        if (quotationOfferId == Guid.Empty || quantity <= 0 || unitPrice < 0m
            || string.IsNullOrWhiteSpace(descriptionAr) || string.IsNullOrWhiteSpace(descriptionEn))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        if (warrantyMonths is < 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new QuotationOfferItem
        {
            QuotationOfferId = quotationOfferId,
            QuotationItemId = quotationItemId,
            ProductVariantId = productVariantId,
            DescriptionAr = descriptionAr.Trim(),
            DescriptionEn = descriptionEn.Trim(),
            Quantity = quantity,
            UnitPrice = Math.Round(unitPrice, 2, MidpointRounding.AwayFromZero),
            LineTotal = Math.Round(unitPrice * quantity, 2, MidpointRounding.AwayFromZero),
            WarrantyMonths = warrantyMonths,
            CreatedAt = now,
        };
    }
}
