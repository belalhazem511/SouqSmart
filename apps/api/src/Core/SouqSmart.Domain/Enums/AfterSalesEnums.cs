namespace SouqSmart.Domain.Enums;

/// <summary>Return lifecycle (status machine §8). Transitions go through ReturnRequest.TransitionTo only.</summary>
public enum ReturnRequestStatus
{
    Requested,
    Approved,
    Rejected,
    AwaitingShipment,
    InTransit,
    Received,
    Inspecting,
    RefundPending,
    Refunded,
    Closed,
    Cancelled,
}

public enum ReturnReason
{
    Damaged,
    WrongItem,
    NotAsDescribed,
    ChangedMind,
    Faulty,
    Other,
}

public enum ReturnItemCondition
{
    Unopened,
    Opened,
    Damaged,
    Faulty,
}

public enum ReturnResolution
{
    Refund,
    Exchange,
    Repair,
}

public enum WarrantyStatus
{
    Active,
    Claimed,
    Expired,
    Void,
}

public enum WarrantyProvider
{
    Vendor,
    Manufacturer,
    Platform,
}

/// <summary>Review moderation. Published is the only public state; Hidden is set by moderation.</summary>
public enum ReviewStatus
{
    Pending,
    Published,
    Hidden,
    Rejected,
}

public enum SupportTicketStatus
{
    Open,
    InProgress,
    WaitingCustomer,
    Resolved,
    Closed,
    Reopened,
}

public enum TicketCategory
{
    General,
    Order,
    Payment,
    Return,
    Product,
    Account,
    Installation,
    Technical,
    Other,
}

public enum TicketPriority
{
    Low,
    Normal,
    High,
    Urgent,
}

public enum ConversationType
{
    Support,
    Order,
    Quotation,
    Vendor,
}

public enum ConversationStatus
{
    Active,
    Closed,
}
