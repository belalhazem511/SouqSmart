using System.Net;
using SouqSmart.Application.Features.Shopping;
using SouqSmart.Domain.Localization;
using SouqSmart.Domain.Security;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S6;

/// <summary>
/// The access matrix for the S6 routes: an absent identity is `401`, a role without the capability
/// is not allowed, and the guest cart stays reachable without any session.
/// </summary>
public sealed class S6RouteAccessTests : IClassFixture<S6TestHost>
{
    private readonly S6TestHost _host;

    public S6RouteAccessTests(S6TestHost host) => _host = host;

    [Fact]
    public async Task Wishlist_routes_need_an_identity()
    {
        var anonymous = _host.CreateBrowser();

        (await anonymous.GetAsync("/api/v1/wishlist")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S4TestSupport.PostAsync(anonymous, "/api/v1/wishlist/items", new { productId = Guid.NewGuid() }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync($"/api/v1/wishlist/items/{Guid.NewGuid()}")).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_signed_in_cart_routes_need_an_identity_but_the_guest_read_does_not()
    {
        var anonymous = _host.CreateBrowser();

        var empty = await anonymous.GetAsync("/api/v1/cart");
        empty.StatusCode.Should().Be(HttpStatusCode.OK, "an absent cart is an empty DTO, never 404");
        (await S4TestSupport.ReadAsync<CartDto>(empty)).Groups.Should().BeEmpty();

        (await S4TestSupport.PostAsync(anonymous, "/api/v1/cart/merge", new { })).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await S4TestSupport.PostAsync(anonymous, "/api/v1/cart/apply-coupon", new { code = "X" })).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_role_without_the_cart_capability_is_not_allowed()
    {
        var (client, _) = await CompanyTestSupport.SignInAsync(
            _host, $"staff.{Guid.NewGuid():N}@example.com", RoleCodes.Staff);

        var response = await client.GetAsync("/api/v1/cart");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_guest_add_without_a_quantity_is_a_validation_error_not_a_cart()
    {
        var guest = _host.CreateBrowser(withOrigin: false);
        var response = await S4TestSupport.PostAsync(guest, "/api/v1/cart/items", new { offerId = Guid.NewGuid(), quantity = 0 });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.ValidationError);
    }
}
