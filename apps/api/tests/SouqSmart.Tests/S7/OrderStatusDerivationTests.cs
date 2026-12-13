using FluentAssertions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;

namespace SouqSmart.Tests.S7;

/// <summary>
/// INV-36 written as a table. Each row is one rule of the contract's derivation table
/// (docs/backend/contracts/orders-payments.md, "Order status derivation"); "all" means all
/// non-cancelled vendor orders.
/// </summary>
public sealed class OrderStatusDerivationTests
{
    [Theory]
    [InlineData(new VendorOrderStatus[0], OrderStatus.PendingPayment)]
    [InlineData(new[] { VendorOrderStatus.PendingPayment }, OrderStatus.PendingPayment)]
    [InlineData(new[] { VendorOrderStatus.PendingPayment, VendorOrderStatus.Paid }, OrderStatus.PendingPayment)]
    [InlineData(new[] { VendorOrderStatus.Paid }, OrderStatus.Paid)]
    [InlineData(new[] { VendorOrderStatus.Paid, VendorOrderStatus.Cancelled }, OrderStatus.Paid)]
    [InlineData(new[] { VendorOrderStatus.Processing }, OrderStatus.Processing)]
    [InlineData(new[] { VendorOrderStatus.Processing, VendorOrderStatus.Paid }, OrderStatus.Processing)]
    [InlineData(new[] { VendorOrderStatus.PartiallyShipped }, OrderStatus.PartiallyShipped)]
    [InlineData(new[] { VendorOrderStatus.PartiallyShipped, VendorOrderStatus.Processing }, OrderStatus.PartiallyShipped)]
    [InlineData(new[] { VendorOrderStatus.Shipped }, OrderStatus.Shipped)]
    [InlineData(new[] { VendorOrderStatus.Shipped, VendorOrderStatus.Delivered }, OrderStatus.Shipped)]
    [InlineData(new[] { VendorOrderStatus.Delivered }, OrderStatus.Delivered)]
    [InlineData(new[] { VendorOrderStatus.Delivered, VendorOrderStatus.Cancelled }, OrderStatus.Delivered)]
    [InlineData(new[] { VendorOrderStatus.Completed }, OrderStatus.Completed)]
    [InlineData(new[] { VendorOrderStatus.Completed, VendorOrderStatus.Cancelled }, OrderStatus.Completed)]
    [InlineData(new[] { VendorOrderStatus.Refunded }, OrderStatus.Refunded)]
    [InlineData(new[] { VendorOrderStatus.Cancelled }, OrderStatus.Cancelled)]
    [InlineData(new[] { VendorOrderStatus.Cancelled, VendorOrderStatus.Cancelled }, OrderStatus.Cancelled)]
    [InlineData(new[] { VendorOrderStatus.PartiallyRefunded, VendorOrderStatus.Paid }, OrderStatus.Paid)]
    [InlineData(new[] { VendorOrderStatus.PartiallyRefunded, VendorOrderStatus.Processing }, OrderStatus.Processing)]
    public void The_parent_status_follows_the_derivation_table(
        VendorOrderStatus[] vendorStatuses,
        OrderStatus expected)
    {
        Order.DeriveStatusFromVendorOrders(vendorStatuses).Should().Be(expected);
    }

    [Fact]
    public void A_parent_is_never_terminal_while_a_vendor_order_is_open()
    {
        var open = new[]
        {
            VendorOrderStatus.PendingPayment,
            VendorOrderStatus.Paid,
            VendorOrderStatus.Processing,
            VendorOrderStatus.PartiallyShipped,
            VendorOrderStatus.Shipped,
        };

        var terminal = new[]
        {
            OrderStatus.Delivered,
            OrderStatus.Completed,
            OrderStatus.Cancelled,
            OrderStatus.Refunded,
        };

        foreach (var state in open)
        {
            terminal.Should().NotContain(
                Order.DeriveStatusFromVendorOrders([state, VendorOrderStatus.Cancelled]),
                $"{state} is still open");
        }
    }
}
