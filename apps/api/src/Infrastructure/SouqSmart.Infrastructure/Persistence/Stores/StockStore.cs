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

        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = db.Database.CurrentTransaction ?? await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
        if (key is not null)
        {
            var existing = await db.InventoryReservations
                .FirstOrDefaultAsync(reservation => reservation.IdempotencyKey == key, cancellationToken);

            if (existing is not null)
            {
                // A retry of the same hold is the same hold, not a second one.
                if (ownsTransaction) await transaction.CommitAsync(cancellationToken);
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
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var inventory = await db.Inventories.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == inventoryId, cancellationToken);

        if (inventory.SellerOfferId != offerId)
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            return null;
        }

        var reservation = InventoryReservation.Create(inventoryId, offerId, quantity, timeToLive, key, now);

        // A hold changes `reserved`, not the on-hand count, so it writes no ledger row. The ledger
        // stays the exact history of on-hand changes (INV-17), and `sum(deltas) = on hand` holds.
        db.InventoryReservations.Add(reservation);

        await db.SaveChangesAsync(cancellationToken);
        if (ownsTransaction) await transaction.CommitAsync(cancellationToken);

        return reservation;
        }
        catch
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> ReleaseReservationAsync(
        Guid reservationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = db.Database.CurrentTransaction ?? await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
        var released = await ReleaseSql(reservationId, now, cancellationToken);

        if (!released)
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (ownsTransaction) await transaction.CommitAsync(cancellationToken);

        return true;
        }
        catch
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> ConfirmReservationAsync(
        Guid reservationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = db.Database.CurrentTransaction ?? await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
        var reservation = await db.InventoryReservations
            .FirstOrDefaultAsync(candidate => candidate.Id == reservationId, cancellationToken);

        if (reservation is null)
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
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
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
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
        if (ownsTransaction) await transaction.CommitAsync(cancellationToken);

        return true;
        }
        catch
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<ExpirySweepResult> ExpireDueReservationsAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (batchSize <= 0)
        {
            return ExpirySweepResult.Empty;
        }

        // The list is only a work queue: the claim below is what makes the release exactly-once,
        // so two workers may read the same ids and only one settles each row.
        var due = await db.InventoryReservations.AsNoTracking()
            .Where(reservation => reservation.Status == ReservationStatus.Active
                                  && reservation.ExpiresAt <= now)
            .OrderBy(reservation => reservation.ExpiresAt)
            .Select(reservation => reservation.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var released = 0;
        var failed = new List<Guid>();

        foreach (var reservationId in due)
        {
            try
            {
                if (await ExpireOneAsync(reservationId, now, cancellationToken))
                {
                    released++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One bad row must not stop the batch. It stays Active and the next pass retries it.
                failed.Add(reservationId);
            }
        }

        return new ExpirySweepResult(released, failed);
    }

    /// <summary>
    /// Settles one hold in its own transaction: claim, restore the reserved units, write exactly one
    /// ledger row. RACE-02 and RACE-17: only an `Active` row past its TTL matches, so a payment that
    /// arrived first leaves nothing to claim, and a second pass finds the row `Expired`.
    /// </summary>
    private async Task<bool> ExpireOneAsync(
        Guid reservationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = db.Database.CurrentTransaction ?? await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
        var claimed = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE inventory_reservations
             SET status = 'Expired', settled_at = {now}, updated_at = {now}
             WHERE id = {reservationId} AND status = 'Active' AND expires_at <= {now}
             """,
            cancellationToken);

        if (claimed != 1)
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        var reservation = await db.InventoryReservations.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == reservationId, cancellationToken);

        var restored = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE inventories
             SET quantity_reserved = quantity_reserved - {reservation.Quantity}, updated_at = {now}
             WHERE id = {reservation.InventoryId} AND quantity_reserved >= {reservation.Quantity}
             """,
            cancellationToken);

        if (restored != 1)
        {
            // Data drift: the hold claims more units than are reserved. Roll the claim back so the
            // row is not left settled without its stock, and let the next pass report it again.
            throw new InvalidOperationException(
                "The reservation release did not match its inventory row.");
        }

        var onHand = await db.Inventories.AsNoTracking()
            .Where(inventory => inventory.Id == reservation.InventoryId)
            .Select(inventory => inventory.QuantityOnHand)
            .SingleAsync(cancellationToken);

        // A release changes the reserved count, not the on-hand count, so the row keeps the ledger
        // invariant (`sum(delta) = on-hand`) with a zero delta. It is still one row per release.
        db.InventoryTransactions.Add(InventoryTransaction.ForHold(
            reservation.InventoryId,
            reservation.SellerOfferId,
            InventoryTransactionType.Release,
            0,
            onHand,
            reservation.Id,
            now,
            "Reservation expired",
            null,
            "InventoryReservation"));

        await db.SaveChangesAsync(cancellationToken);
        if (ownsTransaction) await transaction.CommitAsync(cancellationToken);

        return true;
        }
        catch
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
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

        var ownsTransaction = db.Database.CurrentTransaction is null;
        var transaction = db.Database.CurrentTransaction ?? await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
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
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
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
        if (ownsTransaction) await transaction.CommitAsync(cancellationToken);

        return after;
        }
        catch
        {
            if (ownsTransaction) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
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
