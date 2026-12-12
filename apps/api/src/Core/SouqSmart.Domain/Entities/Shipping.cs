using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

public sealed class Shipment : AuditableEntity
{
    private Shipment() { }

    public string ShipmentNumber { get; private set; } = string.Empty;
    public Guid VendorOrderId { get; private set; }
    public Guid CompanyId { get; private set; }
    public string Carrier { get; private set; } = string.Empty;
    public string? TrackingNumber { get; private set; }
    public ShipmentStatus Status { get; private set; } = ShipmentStatus.Pending;
    public string ShippingAddressSnapshot { get; private set; } = "{}";
    public DateTimeOffset? ShippedAt { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public DateTimeOffset? EstimatedDeliveryAt { get; private set; }
    public Guid? ProofOfDeliveryFileId { get; private set; }
    public string? FailureReason { get; private set; }
    public Guid? ReshippedFromId { get; private set; }
    public uint Version { get; private set; }

    public static Shipment Create(
        string shipmentNumber,
        Guid vendorOrderId,
        Guid companyId,
        string carrier,
        string? trackingNumber,
        string shippingAddressSnapshot,
        DateTimeOffset now) =>
        new()
        {
            ShipmentNumber = shipmentNumber,
            VendorOrderId = vendorOrderId,
            CompanyId = companyId,
            Carrier = carrier,
            TrackingNumber = trackingNumber,
            ShippingAddressSnapshot = shippingAddressSnapshot,
            CreatedAt = now,
        };
}

public sealed class ShippingRate : AuditableEntity
{
    private ShippingRate() { }

    public string Governorate { get; private set; } = string.Empty;
    public string City { get; private set; } = string.Empty;
    public ShippingMethod Method { get; private set; } = ShippingMethod.Standard;
    public decimal BaseFee { get; private set; }
    public decimal PerKgFee { get; private set; }
    public decimal? FreeAbove { get; private set; }
    public short MinDays { get; private set; } = 1;
    public short MaxDays { get; private set; } = 3;
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }
    public uint Version { get; private set; }

    public static ShippingRate Create(
        string governorate,
        string city,
        ShippingMethod method,
        decimal baseFee,
        decimal perKgFee,
        decimal? freeAbove,
        short minDays,
        short maxDays,
        DateTimeOffset effectiveFrom) =>
        new()
        {
            Governorate = governorate,
            City = city,
            Method = method,
            BaseFee = baseFee,
            PerKgFee = perKgFee,
            FreeAbove = freeAbove,
            MinDays = minDays,
            MaxDays = maxDays,
            EffectiveFrom = effectiveFrom,
            CreatedAt = effectiveFrom,
        };
}