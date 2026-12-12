using System.Net;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;

namespace SouqSmart.Tests.S7;

public sealed class S7RouteAccessTests : IClassFixture<S7TestHost>
{
    private readonly S7TestHost _host;

    public S7RouteAccessTests(S7TestHost host) => _host = host;

    [Fact]
    public async Task Checkout_and_order_routes_need_an_identity()
    {
        var anonymous = _host.CreateBrowser();

        (await anonymous.PostAsync("/api/v1/checkout/validate", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync("/api/v1/checkout/confirm", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync("/api/v1/orders")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/v1/orders/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/v1/orders/{Guid.NewGuid()}/tracking")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync($"/api/v1/orders/{Guid.NewGuid()}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync("/api/v1/vendor/orders")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/v1/vendor/orders/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.PatchAsync($"/api/v1/vendor/orders/{Guid.NewGuid()}/status", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/v1/shipments/{Guid.NewGuid()}/tracking")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Shipping_areas_require_an_identity_in_this_build()
    {
        var anonymous = _host.CreateBrowser();
        (await anonymous.GetAsync("/api/v1/shipping/areas")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}