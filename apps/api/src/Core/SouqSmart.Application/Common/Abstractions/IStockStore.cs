using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>The atomic stock operations. Every one is a single statement inside a transaction, so
/// two callers can never both win, and every change writes one ledger row (INV-17).</summary>
public interface IStockStore
{
    /// <summary>
    /// Holds stock: `reserved += quantity` only if free stock allows it, then writes the reservation
    /// and the ledger row. Returns null when the stock was not there (the loser of RACE-01).
    /// </summary>
    Task<InventoryReservation?> CreateReservationAsync(
        Guid offerId,
        Guid inventoryId,
        int quantity,
        TimeSpan timeToLive,
        string? idempotencyKey,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>Releases an active hold once; a second call is a no-op (`false`).</summary>
    Task<bool> ReleaseReservationAsync(Guid reservationId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Confirms an active hold once: reserved and on-hand both drop (the goods left).</summary>
    Task<bool> ConfirmReservationAsync(Guid reservationId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The expiry sweep claims due holds in a batch and releases each once (A-8).</summary>
    Task<int> ExpireDueReservationsAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken);

    /// <summary>
    /// Applies a manual stock change as `quantity_on_hand + delta` only when the result stays at or
    /// above the reserved quantity (RACE-11), then writes the ledger row. Returns the on-hand after.
    /// </summary>
    Task<int?> TryRecordStockAsync(
        Inventory inventory,
        int delta,
        InventoryTransactionType transactionType,
        string? reason,
        Guid? actorUserId,
        string? referenceType,
        Guid? referenceId,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}
