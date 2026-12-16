using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Features.Finance;

/// <summary>
/// The one capture path (INV-41). A verified webhook, an admin transfer confirmation and the COD
/// collection at delivery all call this inside their own transaction, so the payment, the group, the
/// vendor orders, the parent derivation, the ledger and the invoice commit together or not at all
/// (INV-36, INV-45).
/// </summary>
internal static class PaymentCapture
{
    public static async Task<bool> ApplyAsync(
        IFinanceStore finance,
        IOrderStore orders,
        Payment payment,
        Guid? actorUserId,
        string? providerReference,
        string? providerEventId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // One statement decides the winner. Twenty concurrent confirmations enter here; only the row
        // that still reads Pending/Authorized is updated, and every loser writes nothing at all.
        var won = await finance.TryMarkPaymentPaidAsync(
            payment.Id, actorUserId, providerReference, providerEventId, now, cancellationToken);

        if (!won) return false;

        var group = await finance.FindPaymentGroupAsync(payment.PaymentGroupId, cancellationToken);
        if (group is not null)
        {
            await finance.TryMarkPaymentGroupPaidAsync(group.Id, now, cancellationToken);
        }

        var orderId = group?.OrderId;
        if (orderId is null)
        {
            await finance.SaveChangesAsync(cancellationToken);
            return true;
        }

        var order = await orders.FindByIdAsync(orderId.Value, cancellationToken);
        var vendorOrders = await orders.ListVendorOrdersByOrderAsync(orderId.Value, cancellationToken);

        foreach (var vendorOrder in vendorOrders.Where(row => row.Status == VendorOrderStatus.PendingPayment))
        {
            if (await orders.TryTransitionVendorOrderAsync(
                    vendorOrder.Id, vendorOrder.CompanyId, nameof(VendorOrderStatus.PendingPayment),
                    nameof(VendorOrderStatus.Paid), now, "PaymentCaptured", cancellationToken))
            {
                await orders.AddStatusHistoryAsync(
                    OrderStatusHistory.ForVendorOrder(
                        vendorOrder.Id, nameof(VendorOrderStatus.PendingPayment), nameof(VendorOrderStatus.Paid),
                        actorUserId, "PaymentCaptured", now),
                    cancellationToken);
            }
        }

        if (order is not null)
        {
            var fresh = await orders.ListVendorOrdersByOrderAsync(orderId.Value, cancellationToken);
            var derived = Order.DeriveStatusFromVendorOrders(fresh.Select(row => row.Status).ToArray());
            if (order.Status != derived)
            {
                var from = order.Status.ToString();
                if (await orders.TryUpdateOrderStatusAsync(order.Id, from, derived.ToString(), now, cancellationToken))
                {
                    await orders.AddStatusHistoryAsync(
                        OrderStatusHistory.ForOrder(order.Id, from, derived.ToString(), actorUserId, "PaymentCaptured", now),
                        cancellationToken);
                }
            }
        }

        // INV-45: one Sale row per vendor order per payment. The unique index refuses a second one,
        // and the guard below keeps a replay from even attempting it.
        foreach (var vendorOrder in vendorOrders)
        {
            if (await finance.HasSaleLedgerAsync(payment.Id, vendorOrder.Id, cancellationToken)) continue;

            await finance.AddLedgerAsync(
                FinancialTransaction.Record(
                    FinancialTransactionType.Sale,
                    vendorOrder.Subtotal,
                    payment.Currency,
                    now,
                    companyId: vendorOrder.CompanyId,
                    orderId: orderId,
                    vendorOrderId: vendorOrder.Id,
                    paymentId: payment.Id,
                    description: "PaymentCapture"),
                cancellationToken);
        }

        // The invoice content (tax wording, e-invoicing format) is TBD(OD-04); the row and its totals
        // are real, the PDF is not generated yet.
        if (order is not null && await finance.FindSaleInvoiceAsync(order.Id, cancellationToken) is null)
        {
            var number = "INV-" + now.Year + "-" + await finance.NextSequenceAsync("invoice_numbers", cancellationToken);
            await finance.AddInvoiceAsync(
                Invoice.IssueSale(
                    number,
                    order.Id,
                    order.CustomerUserId,
                    order.Subtotal,
                    0m,
                    order.GrandTotal,
                    order.Currency,
                    now),
                cancellationToken);
        }

        await finance.SaveChangesAsync(cancellationToken);
        return true;
    }
}
