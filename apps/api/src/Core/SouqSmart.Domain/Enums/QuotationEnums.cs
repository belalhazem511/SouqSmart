namespace SouqSmart.Domain.Enums;

/// <summary>`01-status-machines.md` §6.</summary>
public enum QuotationRequestStatus
{
    Draft,
    Submitted,
    Open,
    OffersReceived,
    Converted,
    Expired,
    Cancelled,
    Closed,
}

/// <summary>The recipient row is the authorization boundary for vendor quotation access (INV-50).</summary>
public enum QuotationRecipientStatus
{
    Invited,
    Viewed,
    Declined,
    OfferSubmitted,
}

/// <summary>`01-status-machines.md` §7. A sent version is immutable; a revision is a new row.</summary>
public enum QuotationOfferStatus
{
    Draft,
    Submitted,
    Viewed,
    Accepted,
    Declined,
    Withdrawn,
    Expired,
    Superseded,
}
