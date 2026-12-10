namespace SouqSmart.Domain.Enums;

/// <summary>
/// The offer lifecycle. There is no admin offer-approval route in S5, so `PendingReview`/`Rejected`
/// of the domain model are not reachable yet and a paused vendor uses `Inactive` (the selling pause
/// itself is the company flag, never a status transition — A-2).
/// </summary>
public enum OfferStatus
{
    Draft,
    Active,
    Inactive,
    Archived,
}

/// <summary>The ledger entry kinds of `inventory_transactions`.</summary>
public enum InventoryTransactionType
{
    StockIn,
    Adjustment,
    Correction,
    Reservation,
    Release,
    Sale,
    Return,
}

/// <summary>Why a manual stock change happened; required by the contract.</summary>
public enum InventoryReason
{
    Received,
    Correction,
    Damaged,
    Return,
    Other,
}

public enum ReservationStatus
{
    Active,
    Confirmed,
    Released,
    Expired,
}

public enum StockAlertStatus
{
    Active,
    Notified,
    Cancelled,
}

public enum CommissionRuleStatus
{
    Draft,
    Active,
    Retired,
}
