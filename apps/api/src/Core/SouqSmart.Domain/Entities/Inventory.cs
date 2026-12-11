using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// One stock row per offer (`inventories`, INV-16). There is **no** `Available` column: available is
/// `QuantityOnHand - QuantityReserved`, and `QuantityReserved ≤ QuantityOnHand` is a database check.
/// The row version is PostgreSQL's `xmin`, so a stale write cannot overwrite a newer one.
/// </summary>
public sealed class Inventory : AuditableEntity
{
    private Inventory()
    {
    }

    public Guid SellerOfferId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProductVariantId { get; private set; }

    public int QuantityOnHand { get; private set; }

    public int QuantityReserved { get; private set; }

    public int LowStockThreshold { get; private set; }

    public DateTimeOffset? LastCountedAt { get; private set; }

    /// <summary>`xmin` — read by the API to build an `ETag`.</summary>
    public uint Version { get; private set; }

    public int Available => QuantityOnHand - QuantityReserved;

    /// <summary>The low-stock warning level used when a vendor does not set one.</summary>
    public const int DefaultLowStockThreshold = 5;

    public static Inventory Create(
        Guid sellerOfferId,
        Guid companyId,
        Guid productVariantId,
        int quantityOnHand,
        int lowStockThreshold,
        DateTimeOffset now)
    {
        if (quantityOnHand < 0 || lowStockThreshold < 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new Inventory
        {
            SellerOfferId = sellerOfferId,
            CompanyId = companyId,
            ProductVariantId = productVariantId,
            QuantityOnHand = quantityOnHand,
            LowStockThreshold = lowStockThreshold,
            CreatedAt = now,
        };
    }

    /// <summary>
    /// The ledger and the quantity move together: the caller writes exactly one
    /// <see cref="InventoryTransaction"/> from the same operation (INV-17).
    /// </summary>
    public InventoryTransaction RecordStock(
        int delta,
        InventoryTransactionType type,
        InventoryReason? reason,
        string? note,
        Guid? actorUserId,
        DateTimeOffset now,
        Guid? referenceId = null,
        string? referenceType = null)
    {
        if (delta == 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var next = QuantityOnHand + delta;

        // RACE-11: a correction below reserved is refused, never a silent negative.
        if (next < 0 || next < QuantityReserved)
        {
            throw new BusinessRuleException(ErrorCodes.StockCorrectionBelowReserved);
        }

        QuantityOnHand = next;
        MarkUpdated(now);

        return InventoryTransaction.Record(
            Id,
            SellerOfferId,
            type,
            delta,
            next,
            reason,
            note,
            actorUserId,
            referenceType,
            referenceId,
            now);
    }

    public void SetThreshold(int lowStockThreshold, DateTimeOffset now)
    {
        if (lowStockThreshold < 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        LowStockThreshold = lowStockThreshold;
        MarkUpdated(now);
    }

    /// <summary>Used by the conditional SQL paths (`Reservation`/`Release`) which move both counters.</summary>
    public void ApplyReservation(int quantity, DateTimeOffset now)
    {
        if (quantity <= 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        QuantityReserved += quantity;

        if (QuantityReserved > QuantityOnHand)
        {
            throw new BusinessRuleException(ErrorCodes.InsufficientStock);
        }

        MarkUpdated(now);
    }

    public void ReleaseReservation(int quantity, DateTimeOffset now)
    {
        if (quantity <= 0 || QuantityReserved < quantity)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        QuantityReserved -= quantity;
        MarkUpdated(now);
    }
}
