using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;

namespace SouqSmart.Tests.S5;

/// <summary>
/// The snapshot host's stock port. It keeps the domain guards the HTTP tests need — a hold needs
/// free stock, a correction cannot fall below the reserved quantity, and a hold settles once —
/// while the atomic cross-process behaviour is proven on PostgreSQL in <c>StockStoreTests</c>.
/// </summary>
public sealed class InMemoryStockStore(InMemoryOffersStore offers) : IStockStore
{
    public Task<InventoryReservation?> CreateReservationAsync(
        Guid offerId,
        Guid inventoryId,
        int quantity,
        TimeSpan timeToLive,
        string? idempotencyKey,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
        {
            return Task.FromResult<InventoryReservation?>(null);
        }

        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        if (key is not null
            && offers.Reservations.FirstOrDefault(row => row.IdempotencyKey == key) is { } existing)
        {
            return Task.FromResult<InventoryReservation?>(existing);
        }

        var inventory = offers.Inventories.FirstOrDefault(row =>
            row.Id == inventoryId && row.SellerOfferId == offerId);

        if (inventory is null || inventory.Available < quantity)
        {
            return Task.FromResult<InventoryReservation?>(null);
        }

        inventory.ApplyReservation(quantity, now);

        var reservation = InventoryReservation.Create(inventoryId, offerId, quantity, timeToLive, key, now);
        offers.Reservations.Add(reservation);

        return Task.FromResult<InventoryReservation?>(reservation);
    }

    public Task<bool> ReleaseReservationAsync(Guid reservationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var reservation = offers.Reservations.FirstOrDefault(row => row.Id == reservationId);

        if (reservation is not { IsActive: true })
        {
            return Task.FromResult(false);
        }

        reservation.Release(now);
        InventoryOf(reservation)?.ReleaseReservation(reservation.Quantity, now);

        return Task.FromResult(true);
    }

    public Task<bool> ConfirmReservationAsync(Guid reservationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var reservation = offers.Reservations.FirstOrDefault(row => row.Id == reservationId);

        // RACE-02 mirrored: an expired hold is no longer confirmable even before the sweep runs.
        if (reservation is not { IsActive: true } || reservation.IsExpired(now))
        {
            return Task.FromResult(false);
        }

        if (InventoryOf(reservation) is not { } inventory)
        {
            return Task.FromResult(false);
        }

        reservation.Confirm(now);
        inventory.ReleaseReservation(reservation.Quantity, now);
        offers.Transactions.Add(inventory.RecordStock(
            -reservation.Quantity,
            InventoryTransactionType.Sale,
            null,
            null,
            null,
            now,
            reservation.Id));

        return Task.FromResult(true);
    }

    public Task<ExpirySweepResult> ExpireDueReservationsAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (batchSize <= 0)
        {
            return Task.FromResult(ExpirySweepResult.Empty);
        }

        var due = offers.Reservations
            .Where(row => row is { IsActive: true } && row.IsExpired(now))
            .Take(batchSize)
            .ToArray();

        foreach (var reservation in due)
        {
            reservation.Expire(now);

            if (InventoryOf(reservation) is not { } inventory)
            {
                continue;
            }

            inventory.ReleaseReservation(reservation.Quantity, now);

            // Mirrors the EF store: one ledger row per release, zero delta because on-hand is
            // unchanged, so the ledger sum still equals the on-hand count.
            offers.Transactions.Add(InventoryTransaction.ForHold(
                inventory.Id,
                reservation.SellerOfferId,
                InventoryTransactionType.Release,
                0,
                inventory.QuantityOnHand,
                reservation.Id,
                now,
                "Reservation expired",
                null,
                "InventoryReservation"));
        }

        return Task.FromResult(new ExpirySweepResult(due.Length, []));
    }

    public Task<int?> TryRecordStockAsync(
        Inventory inventory,
        int delta,
        InventoryTransactionType transactionType,
        string? reason,
        Guid? actorUserId,
        string? referenceType,
        Guid? referenceId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (delta == 0 || offers.Inventories.FirstOrDefault(row => row.Id == inventory.Id) is not { } target)
        {
            return Task.FromResult<int?>(null);
        }

        try
        {
            offers.Transactions.Add(target.RecordStock(
                delta, transactionType, null, reason, actorUserId, now, referenceId, referenceType));

            return Task.FromResult<int?>(target.QuantityOnHand);
        }
        catch (BusinessRuleException)
        {
            // The domain refuses a correction below reserved (RACE-11); the handler answers 409.
            return Task.FromResult<int?>(null);
        }
    }

    private Inventory? InventoryOf(InventoryReservation reservation) =>
        offers.Inventories.FirstOrDefault(row => row.Id == reservation.InventoryId);
}
