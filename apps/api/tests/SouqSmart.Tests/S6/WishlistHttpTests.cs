using System.Net;
using SouqSmart.Application.Common.Models;
using SouqSmart.Application.Features.Shopping;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S6;

/// <summary>
/// The wishlist routes: one row per user and variant, a repeat answers `200` with the same row, the
/// snapshot price is taken when the row is saved, and a foreign id is `404` like a missing row.
/// </summary>
public sealed class WishlistHttpTests : IClassFixture<S6TestHost>
{
    private readonly S6TestHost _host;

    public WishlistHttpTests(S6TestHost host) => _host = host;

    [Fact]
    public async Task Add_is_idempotent_per_variant_and_the_snapshot_price_is_kept()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("wish.vendor"));
        var (product, variant, _) = _host.SeedOffer(company.Id, 80m, 4, "Wish phone", "WISH-1");

        var (client, csrf) = await _host.CustomerAsync(Unique("wish.buyer"));

        var created = await S1TestHost.PostAsJsonAsync(
            client, "/api/v1/wishlist/items", new { productId = product.Id, variantId = variant.Id }, csrf);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var item = await S4TestSupport.ReadAsync<WishlistItemDto>(created);
        item.ProductId.Should().Be(product.Id);
        item.VariantId.Should().Be(variant.Id);
        item.PriceWhenAdded!.Amount.Should().Be(80m);
        item.InStock.Should().BeTrue();

        var again = await S1TestHost.PostAsJsonAsync(
            client, "/api/v1/wishlist/items", new { productId = product.Id, variantId = variant.Id }, csrf);

        again.StatusCode.Should().Be(HttpStatusCode.OK, "the row already existed");
        (await S4TestSupport.ReadAsync<WishlistItemDto>(again)).Id.Should().Be(item.Id);
        _host.Wishlist.Items.Count(row => row.UserAccountId != Guid.Empty && row.ProductVariantId == variant.Id)
            .Should().Be(1);

        var page = await S4TestSupport.ReadAsync<CursorPage<WishlistItemDto>>(
            await client.GetAsync("/api/v1/wishlist"));
        page.Data.Should().ContainSingle(row => row.Id == item.Id);
        page.NextCursor.Should().BeNull();
    }

    [Fact]
    public async Task A_missing_variant_resolves_to_the_default_variant()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("wish.default"));
        var (product, variant, _) = _host.SeedOffer(company.Id, 60m, 2, "Default wish", "WISHD-1");

        var (client, csrf) = await _host.CustomerAsync(Unique("wish.default.buyer"));
        var response = await S1TestHost.PostAsJsonAsync(
            client, "/api/v1/wishlist/items", new { productId = product.Id }, csrf);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S4TestSupport.ReadAsync<WishlistItemDto>(response)).VariantId.Should().Be(variant.Id);
    }

    [Fact]
    public async Task A_foreign_wishlist_row_is_not_found_and_stays_with_its_owner()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("wish.owner"));
        var (product, variant, _) = _host.SeedOffer(company.Id, 55m, 3, "Owned wish", "WISHO-1");

        var (alice, aliceCsrf) = await _host.CustomerAsync(Unique("wish.alice"));
        var created = await S1TestHost.PostAsJsonAsync(
            alice, "/api/v1/wishlist/items", new { productId = product.Id, variantId = variant.Id }, aliceCsrf);
        var itemId = (await S4TestSupport.ReadAsync<WishlistItemDto>(created)).Id;

        var (bob, bobCsrf) = await _host.CustomerAsync(Unique("wish.bob"));
        (await bob.GetAsync("/api/v1/wishlist")).StatusCode.Should().Be(HttpStatusCode.OK);

        var bobPage = await S4TestSupport.ReadAsync<CursorPage<WishlistItemDto>>(
            await bob.GetAsync("/api/v1/wishlist"));
        bobPage.Data.Should().BeEmpty();

        (await S6TestSupport.DeleteAsync(bob, $"/api/v1/wishlist/items/{itemId}", bobCsrf)).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        (await S6TestSupport.DeleteAsync(alice, $"/api/v1/wishlist/items/{itemId}", aliceCsrf)).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
        (await S6TestSupport.DeleteAsync(alice, $"/api/v1/wishlist/items/{itemId}", aliceCsrf)).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a deleted row is gone");
    }

    [Fact]
    public async Task An_unknown_or_foreign_product_is_not_found()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Unique("wish.draft"));
        var (_, variant, _) = _host.SeedOffer(company.Id, 45m, 1, "Draft wish", "WISHDRAFT-1");

        var (client, csrf) = await _host.CustomerAsync(Unique("wish.draft.buyer"));

        var unknown = await S1TestHost.PostAsJsonAsync(
            client, "/api/v1/wishlist/items", new { productId = Guid.NewGuid() }, csrf);
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // The variant belongs to another product, so the pair is not a valid row either.
        var mismatched = await S1TestHost.PostAsJsonAsync(
            client, "/api/v1/wishlist/items", new { productId = Guid.NewGuid(), variantId = variant.Id }, csrf);
        mismatched.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";
}
