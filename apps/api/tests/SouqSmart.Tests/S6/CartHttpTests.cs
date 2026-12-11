using System.Net;
using SouqSmart.Application.Features.Catalog;
using SouqSmart.Application.Features.Shopping;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S6;

/// <summary>
/// The cart routes over the real pipeline with an in-memory port: the guest token owns exactly one
/// cart, adding merges into the existing line, a dead offer keeps its warning, one coupon per cart,
/// and every write response equals the stored row.
/// </summary>
public sealed class CartHttpTests : IClassFixture<S6TestHost>
{
    private readonly S6TestHost _host;

    public CartHttpTests(S6TestHost host) => _host = host;

    [Fact]
    public async Task A_guest_cart_is_private_to_its_token()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("guest.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 100m, 5, "Guest phone", "GUEST-1");

        var guest = _host.CreateBrowser(withOrigin: false);
        var added = await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 2 });

        added.StatusCode.Should().Be(HttpStatusCode.OK);
        CompanyTestSupport.ReadCookie(added, "ss_cart").Should().NotBeNull("the guest token is the only proof");

        var mine = await S4TestSupport.ReadAsync<CartDto>(await guest.GetAsync("/api/v1/cart"));
        mine.OwnerType.Should().Be("Guest");
        mine.Groups.Should().ContainSingle();
        mine.Groups[0].Items.Should().ContainSingle(item => item.OfferId == offer.Id && item.Quantity == 2);

        var stranger = _host.CreateBrowser(withOrigin: false);
        var other = await S4TestSupport.ReadAsync<CartDto>(await stranger.GetAsync("/api/v1/cart"));
        other.Groups.Should().BeEmpty("another browser has no token for this cart");
        other.Id.Should().Be(Guid.Empty);

        // A forged token reads an empty cart, never someone else's.
        var forged = _host.CreateBrowser(withOrigin: false);
        forged.DefaultRequestHeaders.Add("Cookie", "ss_cart=forged-token");
        var forgedCart = await S4TestSupport.ReadAsync<CartDto>(await forged.GetAsync("/api/v1/cart"));
        forgedCart.Id.Should().Be(Guid.Empty);
    }

    [Fact]
    public async Task Adding_merges_the_line_and_replace_patch_and_delete_follow_the_contract()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("merge.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 50m, 10, "Merge phone", "MERGE-1");

        var guest = _host.CreateBrowser(withOrigin: false);

        await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 });
        var merged = await S4TestSupport.ReadAsync<CartDto>(
            await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 2 }));

        merged.Groups[0].Items.Should().ContainSingle("one line per offer (INV-22)");
        merged.Groups[0].Items[0].Quantity.Should().Be(3);
        merged.Summary.ItemCount.Should().Be(3);

        var replaced = await S4TestSupport.ReadAsync<CartDto>(
            await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 4, replace = true }));
        replaced.Groups[0].Items[0].Quantity.Should().Be(4);

        var itemId = replaced.Groups[0].Items[0].Id;
        var patched = await CompanyTestSupport.PatchAsync(
            guest, $"/api/v1/cart/items/{itemId}", new { quantity = 2 });
        patched.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S4TestSupport.ReadAsync<CartDto>(patched)).Groups[0].Items[0].Quantity.Should().Be(2);

        (await guest.DeleteAsync($"/api/v1/cart/items/{itemId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await guest.DeleteAsync($"/api/v1/cart/items/{itemId}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent, "delete is idempotent");

        (await S4TestSupport.ReadAsync<CartDto>(await guest.GetAsync("/api/v1/cart"))).Groups.Should().BeEmpty();
    }

    [Fact]
    public async Task A_paused_company_keeps_the_line_with_a_warning_instead_of_dropping_it()
    {
        var (vendor, csrf, company, _) = await S4TestSupport.VendorAsync(_host, Unique("paused.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 70m, 5, "Paused phone", "PAUSED-1");

        var guest = _host.CreateBrowser(withOrigin: false);
        await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 });

        (await CompanyTestSupport.PatchAsync(
            vendor, "/api/v1/vendor/selling-status", new { sellingPaused = true }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var cart = await S4TestSupport.ReadAsync<CartDto>(await guest.GetAsync("/api/v1/cart"));

        cart.Groups[0].Items.Should().ContainSingle("a dead line stays visible (INV-24)");
        cart.Groups[0].Items[0].IsAvailable.Should().BeFalse();
        cart.Groups[0].Items[0].UnavailableReason.Should().Be(ErrorCodes.CartItemUnavailable);
        cart.Warnings.Should().ContainSingle(warning =>
            warning.Code == ErrorCodes.CartItemUnavailable && warning.ItemId == cart.Groups[0].Items[0].Id);
        cart.Summary.Subtotal.Amount.Should().Be(0m, "an unavailable line is not charged");
    }

    [Fact]
    public async Task One_coupon_per_cart_and_the_summary_uses_the_coupon_rule()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("coupon.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 100m, 10, "Coupon phone", "COUPON-1");
        _host.SeedCoupon("SAVE10", 10m);
        _host.SeedCoupon("SAVE20", 20m);

        var (client, csrf) = await _host.CustomerAsync(Unique("coupon.buyer"));
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 2 }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var applied = await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/apply-coupon", new { code = "save10" }, csrf);
        applied.StatusCode.Should().Be(HttpStatusCode.OK);

        var cart = await S4TestSupport.ReadAsync<CartDto>(applied);
        cart.Coupon!.Code.Should().Be("SAVE10", "the code is stored normalized");
        cart.Summary.Subtotal.Amount.Should().Be(200m);
        cart.Summary.Discount.Amount.Should().Be(20m);
        cart.Summary.GrandTotal.Amount.Should().Be(180m);

        var second = await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/apply-coupon", new { code = "SAVE20" }, csrf);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(second)).Code.Should().Be(ErrorCodes.CouponNotStackable);

        // Re-applying the same code is idempotent.
        (await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/apply-coupon", new { code = "SAVE10" }, csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var removed = await S6TestSupport.DeleteAsync(client, "/api/v1/cart/coupon", csrf);
        removed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S4TestSupport.ReadAsync<CartDto>(removed)).Coupon.Should().BeNull();
        (await S6TestSupport.DeleteAsync(client, "/api/v1/cart/coupon", csrf)).StatusCode
            .Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_exhausted_coupon_is_refused_with_its_own_code()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("exhausted.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 40m, 5, "Exhausted phone", "EXHAUST-1");
        _host.SeedCoupon("GONE", 10m, maxRedemptions: 0);

        var (client, csrf) = await _host.CustomerAsync(Unique("exhausted.buyer"));
        await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, csrf);

        var response = await S1TestHost.PostAsJsonAsync(client, "/api/v1/cart/apply-coupon", new { code = "GONE" }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.CouponExhausted);
    }

    [Fact]
    public async Task Every_write_response_equals_the_stored_cart_row()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("stored.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 30m, 6, "Stored phone", "STORED-1");

        var guest = _host.CreateBrowser(withOrigin: false);
        var added = await S4TestSupport.ReadAsync<CartDto>(
            await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }));

        var stored = _host.Shopping.Items.Single(item => item.SellerOfferId == offer.Id);
        added.Groups[0].Items[0].Quantity.Should().Be(stored.Quantity);
        added.Groups[0].Items[0].UnitPrice.Amount.Should().Be(stored.UnitPriceSnapshot);
        added.Groups[0].Items[0].LineTotal.Amount.Should().Be(stored.UnitPriceSnapshot * stored.Quantity);

        var patched = await S4TestSupport.ReadAsync<CartDto>(
            await CompanyTestSupport.PatchAsync(guest, $"/api/v1/cart/items/{stored.Id}", new { quantity = 5 }));

        var afterPatch = _host.Shopping.Items.Single(item => item.Id == stored.Id);
        patched.Groups[0].Items[0].Quantity.Should().Be(afterPatch.Quantity);
        afterPatch.Quantity.Should().Be(5);

        var cartRow = _host.Shopping.Carts.Single(cart => cart.Id == patched.Id);
        cartRow.Status.ToString().Should().Be("Active");
    }

    [Fact]
    public async Task Another_customer_can_not_read_or_delete_your_line()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("owner.vendor"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 20m, 5, "Owner phone", "OWNER-1");

        var (alice, aliceCsrf) = await _host.CustomerAsync(Unique("alice"));
        var aliceCart = await S4TestSupport.ReadAsync<CartDto>(
            await S1TestHost.PostAsJsonAsync(alice, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, aliceCsrf));
        var itemId = aliceCart.Groups[0].Items[0].Id;

        var (bob, bobCsrf) = await _host.CustomerAsync(Unique("bob"));
        var bobCart = await S4TestSupport.ReadAsync<CartDto>(await bob.GetAsync("/api/v1/cart"));
        bobCart.Groups.Should().BeEmpty();

        (await S6TestSupport.DeleteAsync(bob, $"/api/v1/cart/items/{itemId}", bobCsrf)).StatusCode
            .Should().Be(HttpStatusCode.NoContent, "the answer cannot reveal that the id exists");

        var stillThere = await S4TestSupport.ReadAsync<CartDto>(await alice.GetAsync("/api/v1/cart"));
        stillThere.Groups[0].Items.Should().ContainSingle(item => item.Id == itemId);
    }

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";
}
