using Microsoft.EntityFrameworkCore;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Infrastructure.Persistence.Stores;

/// <summary>
/// The atomic stock operations (INV-16, INV-17, RACE-01, RACE-11, A-8).
///
/// Nothing here reads a quantity into memory and writes it back. Each operation is one conditional
/// statement — `WHERE quantity_on_hand - quantity_reserved >= n`, or a status predicate for a hold —
/// so the database decides the winner, and the ledger row is written in the same transaction.
/// </summary>
public sealed class StockStore(SouqSmartDbContext db) : IStockStore
{
    public async Task<InventoryReservation?> CreateReservationAsync(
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
            return null;
        }

        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (key is not null)
        {
            var existing = await db.InventoryReservations
                .FirstOrDefaultAsync(reservation => reservation.IdempotencyKey == key, cancellationToken);

            if (existing is not null)
            {
                // A retry of the same hold is the same hold, not a second one.
                await transaction.CommitAsync(cancellationToken);
                return existing;
            }
        }

        var reserved = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE inventories
             SET quantity_reserved = quantity_reserved + {quantity}, updated_at = {now}
             WHERE id = {inventoryId} AND quantity_on_hand - quantity_reserved >= {quantity}
             """,
            cancellationToken);

        if (reserved != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var inventory = await db.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == inventoryId, cancellationToken);

        if (inventory.SellerOfferId != offerId)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var reservation = InventoryReservation.Create(inventoryId, offerId, quantity, timeToLive, key, now);

        // A hold changes `reserved`, not the on-hand count, so it writes no ledger row. The ledger
        // stays the exact history of on-hand changes (INV-17), and `sum(deltas) = on hand` holds.
        db.InventoryReservations.Add(reservation);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return reservation;
    }

    public async Task<bool> ReleaseReservationAsync(
        Guid reservationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var released = await ReleaseSql(reservationId, now, cancellationToken);

        if (!released)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    public async Task<bool> ConfirmReservationAsync(
        Guid reservationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var reservation = await db.InventoryReservations
            .FirstOrDefaultAsync(candidate => candidate.Id == reservationId, cancellationToken);

        if (reservation is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        // One statement claims the hold and moves both counters; a second confirm finds no row.
        // RACE-02: the expiry boundary is checked here too, so a payment that arrives after the TTL
        // but before the sweep can never consume the stock.
        var confirmed = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             WITH claimed AS (
                 UPDATE inventory_reservations
                 SET status = 'Confirmed', settled_at = {now}, updated_at = {now}
                 WHERE id = {reservationId} AND status = 'Active' AND expires_at > {now}
                 RETURNING inventory_id, quantity)
             UPDATE inventories i
             SET quantity_reserved = i.quantity_reserved - claimed.quantity,
                 quantity_on_hand = i.quantity_on_hand - claimed.quantity,
                 updated_at = {now}
             FROM claimed
             WHERE i.id = claimed.inventory_id
             """,
            cancellationToken);

        if (confirmed != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var inventory = await db.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == reservation.InventoryId, cancellationToken);

        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            reservation.InventoryId,
            reservation.SellerOfferId,
            InventoryTransactionType.Sale,
            reservation.Quantity,
            inventory.QuantityOnHand,
            reservation.Id,
            now));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    public async Task<int> ExpireDueReservationsAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (batchSize <= 0)
        {
            return 0;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // `FOR UPDATE SKIP LOCKED` lets two workers run at once without releasing a hold twice.
        var released = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             WITH due AS (
                 SELECT id, inventory_id, seller_offer_id, quantity
                 FROM inventory_reservations
                 WHERE status = 'Active' AND expires_at <= {now}
                 ORDER BY expires_at
                 LIMIT {batchSize}
                 FOR UPDATE SKIP LOCKED),
             expired AS (
                 UPDATE inventory_reservations r
                 SET status = 'Expired', settled_at = {now}, updated_at = {now}
                 FROM due
                 WHERE r.id = due.id
                 RETURNING r.id, due.inventory_id, due.seller_offer_id, due.quantity)
             UPDATE inventories i
             SET quantity_reserved = i.quantity_reserved - expired.quantity,
                 updated_at = {now}
             FROM expired
             WHERE i.id = expired.inventory_id
             RETURNING i.id
             """,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return released;
    }

    public async Task<int?> TryRecordStockAsync(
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
        if (delta == 0)
        {
            return null;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // RACE-11 and INV-16 in one predicate: the result can never be negative or below reserved.
        var updated = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE inventories
             SET quantity_on_hand = quantity_on_hand + {delta}, updated_at = {now}
             WHERE id = {inventory.Id}
               AND quantity_on_hand + {delta} >= quantity_reserved
               AND quantity_on_hand + {delta} >= 0
             """,
            cancellationToken);

        if (updated != 1)
        {
            await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var after = await db.Inventories.AsNoTracking()
            .Where(candidate => candidate.Id == inventory.Id)
            .Select(candidate => candidate.QuantityOnHand)
            .SingleAsync(cancellationToken);

        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            inventory.Id,
            inventory.SellerOfferId,
            transactionType,
            delta,
            after,
            referenceId,
            now,
            reason,
            actorUserId,
            referenceType));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return after;
    }

    private async Task<bool> ReleaseSql(Guid reservationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var released = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             WITH claimed AS (
                 UPDATE inventory_reservations
                 SET status = 'Released', settled_at = {now}, updated_at = {now}
                 WHERE id = {reservationId} AND status = 'Active'
                 RETURNING inventory_id, seller_offer_id, quantity)
             UPDATE inventories i
             SET quantity_reserved = i.quantity_reserved - claimed.quantity,
                 updated_at = {now}
             FROM claimed
             WHERE i.id = claimed.inventory_id
             """,
            cancellationToken);

        return released == 1;
    }
}
