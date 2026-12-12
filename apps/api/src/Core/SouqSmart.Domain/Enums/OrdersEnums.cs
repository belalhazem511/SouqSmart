namespace SouqSmart.Domain.Enums;

public enum OrderStatus
{
    PendingPayment,
    Paid,
    Processing,
    PartiallyShipped,
    Shipped,
    Delivered,
    Completed,
    Cancelled,
    Refunded,
}

public enum VendorOrderStatus
{
    PendingPayment,
    Paid,
    Processing,
    PartiallyShipped,
    Shipped,
    Delivered,
    Completed,
    Cancelled,
    PartiallyRefunded,
    Refunded,
}

public enum OrderItemStatus
{
    Ordered,
    Cancelled,
    Returned,
    Refunded,
}

public enum PaymentGroupStatus
{
    Pending,
    Processing,
    Paid,
    Failed,
    Cancelled,
    Expired,
}

public enum PaymentStatus
{
    Pending,
    Authorized,
    Paid,
    PartiallyRefunded,
    Refunded,
    Failed,
    Cancelled,
    Expired,
}

public enum PaymentMethod
{
    Card,
    Wallet,
    BankTransfer,
    Cod,
}

public enum FulfillmentType
{
    Vendor,
    Platform,
}

public enum ShipmentStatus
{
    Pending,
    LabelCreated,
    PickedUp,
    InTransit,
    OutForDelivery,
    Delivered,
    Failed,
    Returned,
    Cancelled,
}

public enum ShippingMethod
{
    Standard,
    Express,
    SameDay,
    Pickup,
    Installation,
}

public enum IdempotencyStatus
{
    InProgress,
    Completed,
    Failed,
}

public enum InvoiceType
{
    Sale,
    Commission,
    Refund,
    Subscription,
}