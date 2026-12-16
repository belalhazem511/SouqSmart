using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// Append-only ledger (`inventory_transactions`, INV-17). There is no mutator: a row is created and
/// never changed. A database trigger refuses UPDATE and DELETE, so the rule survives a raw query.
/// </summary>
public sealed class InventoryTransaction : AuditableEntity
{
    private InventoryTransaction()
    {
    }

    public Guid InventoryId { get; private set; }

    public Guid SellerOfferId { get; private set; }

    public InventoryTransactionType Type { get; private set; }

    public int QuantityDelta { get; private set; }

    /// <summary>On-hand after the operation — what the reconciliation query checks.</summary>
    public int QuantityAfter { get; private set; }

    /// <summary>Units freed by a `Release` row (S7). Null for legacy rows written before S7;
    /// zero for every other row type written after S7.</summary>
    public int? QuantityReleased { get; private set; }

    public string? ReferenceType { get; private set; }

    public Guid? ReferenceId { get; private set; }

    public string? Reason { get; private set; }

    public Guid? ActorUserId { get; private set; }

    internal static InventoryTransaction Record(
        Guid inventoryId,
        Guid sellerOfferId,
        InventoryTransactionType type,
        int quantityDelta,
        int quantityAfter,
        InventoryReason? reason,
        string? note,
        Guid? actorUserId,
        string? referenceType,
        Guid? referenceId,
        DateTimeOffset now) => new()
    {
        InventoryId = inventoryId,
        SellerOfferId = sellerOfferId,
        Type = type,
        QuantityDelta = quantityDelta,
        QuantityAfter = quantityAfter,
        Reason = Describe(reason, note),
        ActorUserId = actorUserId,
        ReferenceType = referenceType,
        ReferenceId = referenceId,
        CreatedAt = now,
    };

    private static string? Describe(InventoryReason? reason, string? note)
    {
        if (reason is null)
        {
            return note;
        }

        var label = reason.Value.ToString();
        return string.IsNullOrWhiteSpace(note) ? label : $"{label}: {note.Trim()}";
    }

    /// <summary>The one place that turns an inventory delta into a ledger row for a reservation.</summary>
    internal static InventoryTransaction ForReservation(
        Guid inventoryId,
        Guid sellerOfferId,
        InventoryTransactionType type,
        int quantity,
        int quantityAfter,
        Guid? referenceId,
        DateTimeOffset now)
    {
        if (quantity <= 0)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return new InventoryTransaction
        {
            InventoryId = inventoryId,
            SellerOfferId = sellerOfferId,
            Type = type,
            QuantityDelta = type is InventoryTransactionType.Reservation or InventoryTransactionType.Sale
                ? -quantity
                : quantity,
            QuantityAfter = quantityAfter,
            ReferenceType = "InventoryReservation",
            ReferenceId = referenceId,
            CreatedAt = now,
        };
    }

    /// <summary>
    /// The row written by a stock operation. `QuantityAfter` is always the resulting on-hand, so the
    /// reconciliation query (sum of deltas = on-hand) holds even for the hold and release rows.
    /// </summary>
    public static InventoryTransaction ForHold(
        Guid inventoryId,
        Guid sellerOfferId,
        InventoryTransactionType type,
        int quantity,
        int quantityAfter,
        Guid? referenceId,
        DateTimeOffset now,
        string? reason = null,
        Guid? actorUserId = null,
        string? referenceType = null) => new()
    {
        InventoryId = inventoryId,
        SellerOfferId = sellerOfferId,
        Type = type,
        QuantityDelta = type switch
        {
            InventoryTransactionType.Reservation => -quantity,
            InventoryTransactionType.Sale => -quantity,
            _ => quantity,
        },
        QuantityAfter = quantityAfter,
        QuantityReleased = type == InventoryTransactionType.Release ? quantity : 0,
        ReferenceType = referenceType ?? (type is InventoryTransactionType.Reservation
            or InventoryTransactionType.Release or InventoryTransactionType.Sale
            ? "InventoryReservation"
            : null),
        ReferenceId = referenceId,
        Reason = reason,
        ActorUserId = actorUserId,
        CreatedAt = now,
    };
}
