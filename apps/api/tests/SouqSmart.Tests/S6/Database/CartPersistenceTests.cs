using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Shopping;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S6.Database;

/// <summary>
/// The S6 constraints and the merge race on real PostgreSQL. The database is the authoritative layer
/// for the XOR owner, one active cart per user, one line per offer and one coupon code; the parallel
/// merge proves RACE-16 with real connections, not a lock in the test process.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CartPersistenceTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_owner_check_refuses_a_cart_with_two_owners()
    {
        var seed = await SeedAsync();

        await using var db = fixture.CreateContext();

        var act = () => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO carts (id, user_account_id, guest_token_hash, status, currency, expires_at, created_at)"
            + " VALUES (gen_random_uuid(), {0}, 'both', 'Active', 'EGP', now(), now())",
            seed.UserId);

        var error = await act.Should().ThrowAsync<PostgresException>();
        error.Which.SqlState.Should().Be("23514", "ck_carts_one_owner");
    }

    [Fact]
    public async Task A_user_has_one_active_cart_and_a_guest_token_is_unique()
    {
        var seed = await SeedAsync();

        await using (var db = fixture.CreateContext())
        {
            db.Carts.Add(Cart.CreateForUser(seed.UserId, Now));
            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateContext())
        {
            db.Carts.Add(Cart.CreateForUser(seed.UserId, Now));

            var act = () => db.SaveChangesAsync();
            await act.Should().ThrowAsync<Exception>("ux_carts_active_user");
        }

        await using (var db = fixture.CreateContext())
        {
            db.Carts.Add(Cart.CreateForGuest("same-hash", Now));
            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateContext())
        {
            db.Carts.Add(Cart.CreateForGuest("same-hash", Now));

            var act = () => db.SaveChangesAsync();
            await act.Should().ThrowAsync<Exception>("ux_carts_guest_token");
        }
    }

    [Fact]
    public async Task One_line_per_offer_and_one_row_per_coupon_code()
    {
        var seed = await SeedAsync();

        await using var db = fixture.CreateContext();
        var cart = Cart.CreateForUser(seed.UserId, Now);
        db.Carts.Add(cart);
        db.CartItems.Add(CartItem.Create(cart.Id, seed.OfferId, 1, 10m, "EGP", Now));
        await db.SaveChangesAsync();

        db.CartItems.Add(CartItem.Create(cart.Id, seed.OfferId, 2, 10m, "EGP", Now));

        var duplicateLine = () => db.SaveChangesAsync();
        await duplicateLine.Should().ThrowAsync<Exception>("ux_cart_items_cart_offer");

        await using var other = fixture.CreateContext();
        other.Coupons.Add(Coupon.Create("SAVE", CouponDiscountType.Percentage, 10m, null, 0m, null, null, null, Now));
        await other.SaveChangesAsync();

        other.Coupons.Add(Coupon.Create("SAVE", CouponDiscountType.FixedAmount, 5m, null, 0m, null, null, null, Now));

        var duplicateCode = () => other.SaveChangesAsync();
        await duplicateCode.Should().ThrowAsync<Exception>("ux_coupons_code");
    }

    [Fact]
    public async Task One_coupon_usage_per_order_is_a_unique_key()
    {
        var seed = await SeedAsync();
        await using var db = fixture.CreateContext();
        db.Coupons.Add(Coupon.Create("USED", CouponDiscountType.Percentage, 5m, null, 0m, null, null, null, Now));
        await db.SaveChangesAsync();

        var profile = CustomerProfile.Create(seed.UserId, "Shopper", "Shopper", Now);
        db.CustomerProfiles.Add(profile);
        await db.SaveChangesAsync();

        var order = Order.Create("SS-TEST-" + Guid.NewGuid().ToString("N")[..8], seed.UserId, profile.Id, "EGP", 5m, 0m, 0m, 0m, 5m, null, null, "{}", null, null, null, Now);
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        var orderId = order.Id;

        var coupon = await db.Coupons.SingleAsync(candidate => candidate.Code == "USED");
        db.CouponUsages.Add(CouponUsage.Create(coupon.Id, seed.UserId, orderId, 5m, Now));
        await db.SaveChangesAsync();

        db.CouponUsages.Add(CouponUsage.Create(coupon.Id, seed.UserId, orderId, 5m, Now));

        var act = () => db.SaveChangesAsync();
        await act.Should().ThrowAsync<Exception>("ux_coupon_usages_coupon_order");
    }

    [Fact]
    public async Task Twenty_parallel_merges_have_exactly_one_winner()
    {
        var seed = await SeedAsync();
        Guid cartId;

        await using (var db = fixture.CreateContext())
        {
            var guest = Cart.CreateForGuest($"merge-{Guid.NewGuid():N}", Now);
            db.Carts.Add(guest);
            db.CartItems.Add(CartItem.Create(guest.Id, seed.OfferId, 1, 10m, "EGP", Now));
            await db.SaveChangesAsync();
            cartId = guest.Id;
        }

        var wins = 0;
        var tasks = Enumerable.Range(0, 20).Select(async _ =>
        {
            await using var db = fixture.CreateContext();
            var won = await new CartStore(db).TryMarkConvertedAsync(cartId, Now, default);

            if (won)
            {
                Interlocked.Increment(ref wins);
            }
        });

        await Task.WhenAll(tasks);

        wins.Should().Be(1, "only the winner of Active → Converted merges (RACE-16)");

        await using var check = fixture.CreateContext();
        (await check.Carts.AsNoTracking().SingleAsync(cart => cart.Id == cartId)).Status
            .Should().Be(CartStatus.Converted);

        await using var second = fixture.CreateContext();
        (await new CartStore(second).TryMarkConvertedAsync(cartId, Now, default)).Should().BeFalse();
    }

    [Fact]
    public async Task The_add_and_update_responses_equal_the_database()
    {
        var seed = await SeedAsync();

        await using var db = fixture.CreateContext();
        var store = new CartStore(db);
        var accessor = Substitute.For<ICallerContextAccessor>();
        accessor.Caller.Returns(new CallerContext(
            seed.UserId,
            Guid.NewGuid(),
            RoleCodes.Customer,
            [RoleCodes.Customer],
            Permissions.ForRoles([RoleCodes.Customer])));

        var clock = new FixedClock(Now);

        var added = await new AddCartItemHandler(store, accessor, clock).Handle(
            new AddCartItemCommand(seed.OfferId, 2, false, null),
            default);

        added.Groups.Should().ContainSingle();
        added.Groups[0].Items[0].Quantity.Should().Be(2);
        added.Groups[0].Items[0].UnitPrice.Amount.Should().Be(25m);
        added.Summary.Subtotal.Amount.Should().Be(50m);

        var storedItem = await db.CartItems.AsNoTracking().SingleAsync(item => item.CartId == added.Id);
        added.Groups[0].Items[0].Quantity.Should().Be(storedItem.Quantity);
        added.Groups[0].Items[0].LineTotal.Amount.Should().Be(25m * storedItem.Quantity);

        var patched = await new UpdateCartItemHandler(store, accessor, clock).Handle(
            new UpdateCartItemCommand(storedItem.Id, 3, null),
            default);

        patched.Groups[0].Items[0].Quantity.Should().Be(3);
        (await db.CartItems.AsNoTracking().SingleAsync(item => item.Id == storedItem.Id)).Quantity
            .Should().Be(3, "the response is the committed row");
    }

    [Fact]
    public async Task The_wishlist_is_owner_scoped_and_the_duplicate_row_is_refused()
    {
        var seed = await SeedAsync();
        var otherUser = await AddUserAsync();

        await using var db = fixture.CreateContext();
        var store = new WishlistStore(db);

        var item = WishlistItem.Create(seed.UserId, seed.VariantId, 25m, "EGP", Now);
        await store.AddAsync(item, default);
        await store.SaveChangesAsync(default);

        (await store.FindAsync(seed.UserId, item.Id, default)).Should().NotBeNull();
        (await store.FindAsync(otherUser, item.Id, default)).Should().BeNull();

        var mine = await store.ListAsync(seed.UserId, null, null, 10, default);
        mine.Should().ContainSingle(row => row.Item.Id == item.Id);
        mine[0].CurrentPrice.Should().Be(25m);
        mine[0].Available.Should().Be(4);

        (await store.ListAsync(otherUser, null, null, 10, default)).Should().BeEmpty();

        await using var duplicate = fixture.CreateContext();
        duplicate.WishlistItems.Add(WishlistItem.Create(seed.UserId, seed.VariantId, 25m, "EGP", Now));

        var act = () => duplicate.SaveChangesAsync();
        await act.Should().ThrowAsync<Exception>("ux_wishlist_items_user_variant");
    }

    private async Task<Guid> AddUserAsync()
    {
        await using var db = fixture.CreateContext();
        var user = UserAccount.Register(
            $"shopper-{Guid.NewGuid():N}@example.com", "hash", "Shopper", "Two",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(user);
        await db.SaveChangesAsync();

        return user.Id;
    }

    private sealed record Seed(Guid UserId, Guid CompanyId, Guid OfferId, Guid VariantId);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();

        var companyType = CompanyType.Create(
            Guid.NewGuid(), $"cart-seller-{Guid.NewGuid():N}"[..24], "بائع", "Seller");
        db.CompanyTypes.Add(companyType);

        var company = Company.CreateDraft(
            $"cart-seller-{Guid.NewGuid():N}"[..24], "بائع", "Seller", "بائع", "Seller",
            companyType.Id, $"cart-{Guid.NewGuid():N}@example.com",
            $"+201{Random.Shared.Next(100000000, 999999999)}", null, null, Now);
        db.Companies.Add(company);

        var user = UserAccount.Register(
            $"shopper-{Guid.NewGuid():N}@example.com", "hash", "Shopper", "One",
            AccountType.Individual, "en", Now);
        db.UserAccounts.Add(user);

        var category = Category.Create(
            null, $"cart-cat-{Guid.NewGuid():N}"[..20], "تصنيف", "Category", null, null, null, 0, Now);
        db.Categories.Add(category);

        var product = Product.Create(
            $"cart-phone-{Guid.NewGuid():N}"[..24], "هاتف", "Phone", "short", "short", "full", "full",
            null, category.Id, company.Id, Now);
        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(product);

        var variant = ProductVariant.Create(
            product.Id, $"CART-{Guid.NewGuid():N}"[..16], "نسخة", "Variant", null,
            new Dictionary<string, string>(), null, null, null, null, true, Now);
        db.ProductVariants.Add(variant);

        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlRawAsync(
            "UPDATE companies SET status = 'Approved' WHERE id = {0}", company.Id);

        var offer = SellerOffer.Create(
            product.Id, variant.Id, company.Id, 25m, null, 1, null, null, null, true, Now);
        db.SellerOffers.Add(offer);
        db.Inventories.Add(Inventory.Create(offer.Id, company.Id, variant.Id, 4, 1, Now));

        await db.SaveChangesAsync();

        return new Seed(user.Id, company.Id, offer.Id, variant.Id);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
