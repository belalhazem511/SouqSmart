using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Finance;
using SouqSmart.Application.Features.Orders;
using SouqSmart.Domain.Entities;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S4;
using SouqSmart.Tests.S7;
using SouqSmart.Tests.S8;

namespace SouqSmart.Tests.Authorization;

/// <summary>
/// Closes the non-owner and wrong-role test gaps the 160-route sweep found:
/// PATCH /notifications/:id/read with another user's real row, POST /files/uploads/:id/complete,
/// POST /payments/:id/retry and /transfer-proof, GET and POST /admin/companies,
/// POST /admin/settlements. All of these already enforced ownership in the handler; the sweep added
/// the proof. No handler change was needed (0 defects).
/// </summary>
public sealed class AuthorizationSweepGapTests : IClassFixture<S8TestHost>
{
    private readonly S8TestHost _host;

    public AuthorizationSweepGapTests(S8TestHost host) => _host = host;

    private static string Email(string prefix) => $"{prefix}.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Creating_an_offer_needs_an_approved_seller_and_a_published_product_not_product_ownership()
    {
        // INV-13 / shared catalog: Product has no CompanyId; any approved company may offer on an
        // existing published product. The gateway is the seller capability and the Published status,
        // and the variant must belong to the product in the path (AuthorizationSweepTests).
        var (clientA, csrfA, _, _) = await S4TestSupport.VendorAsync(_host, Email("sweep.offer.a"));
        var (clientB, csrfB, companyB, _) = await S4TestSupport.VendorAsync(_host, Email("sweep.offer.b"));
        var category = _host.SeedCategory($"sweep-{Guid.NewGuid():N}"[..30], "Sweep Offer");
        var product = _host.SeedCompanyProduct(companyB.Id, category.Id, "Sweep product", "SWPO");
        var variant = _host.Catalog.Variants.Single(candidate => candidate.ProductId == product.Id);
        var body = new
        {
            variantId = variant.Id,
            price = 100m,
            compareAtPrice = (decimal?)null,
            minOrderQuantity = 1,
            maxOrderQuantity = (int?)null,
            initialQuantity = 5,
            lowStockThreshold = 2,
            deliveryEstimateDays = (object?)null,
            publish = true,
        };

        var otherSeller = await S4TestSupport.PostAsync(clientA, $"/api/v1/vendor/products/{product.Id}/offers", body, csrfA);
        otherSeller.StatusCode.Should().Be(HttpStatusCode.Created, "an approved company may offer on any published catalog product (INV-13)");

        var owner = await S4TestSupport.PostAsync(clientB, $"/api/v1/vendor/products/{product.Id}/offers", body, csrfB);
        owner.StatusCode.Should().Be(HttpStatusCode.Created);

        // A customer session is refused before the handler: the route needs the vendor capability.
        var (customer, customerCsrf) = await _host.CustomerAsync(Email("sweep.offer.customer"));
        var refused = await S4TestSupport.PostAsync(customer, $"/api/v1/vendor/products/{product.Id}/offers", body, customerCsrf);
        refused.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.BadRequest);
        refused.StatusCode.Should().NotBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Another_user_cannot_delete_an_address_they_do_not_own()
    {
        await using var host = new S2TestHost();
        var (owner, ownerCsrf) = await CompanyTestSupport.SignInAsync(host, Email("sweep.addr.owner"));
        var (intruder, intruderCsrf) = await CompanyTestSupport.SignInAsync(host, Email("sweep.addr.intruder"));

        var created = await S1TestHost.PostAsJsonAsync(owner, "/api/v1/account/addresses", new
        {
            label = "Home",
            recipientName = "Owner",
            phone = "+201000000001",
            governorate = "Cairo",
            city = "Nasr City",
            line1 = "1 First Street",
        }, ownerCsrf);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var addressId = (await S4TestSupport.ReadAsync<System.Text.Json.JsonElement>(created))
            .GetProperty("id").GetGuid();

        var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/account/addresses/{addressId}");
        delete.Headers.Add("X-CSRF-TOKEN", intruderCsrf);
        (await intruder.SendAsync(delete)).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "another user's address looks missing, and delete is not a silent success");

        // The owner still sees the row; the foreign delete removed nothing.
        var list = await S4TestSupport.ReadAsync<System.Text.Json.JsonElement>(await owner.GetAsync("/api/v1/account/addresses"));
        list.GetArrayLength().Should().Be(1);
        list[0].GetProperty("id").GetGuid().Should().Be(addressId);
    }

    [Fact]
    public async Task Every_S4_route_refuses_an_anonymous_caller()
    {
        var anonymous = _host.CreateBrowser(withOrigin: false);
        var id = Guid.NewGuid();
        var routes = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, "/api/v1/vendor/products"),
            (HttpMethod.Post, "/api/v1/vendor/products"),
            (HttpMethod.Patch, $"/api/v1/vendor/products/{id}"),
            (HttpMethod.Post, "/api/v1/vendor/products/import/preview"),
            (HttpMethod.Post, "/api/v1/vendor/products/import/confirm"),
            (HttpMethod.Post, "/api/v1/vendor/brand-requests"),
            (HttpMethod.Post, "/api/v1/vendor/category-requests"),
            (HttpMethod.Get, "/api/v1/admin/products"),
            (HttpMethod.Post, $"/api/v1/admin/products/{id}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/products/{id}/reject"),
            (HttpMethod.Get, "/api/v1/admin/brand-requests"),
            (HttpMethod.Post, $"/api/v1/admin/brand-requests/{id}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/brand-requests/{id}/reject"),
            (HttpMethod.Get, "/api/v1/admin/category-requests"),
            (HttpMethod.Post, $"/api/v1/admin/category-requests/{id}/approve"),
            (HttpMethod.Post, $"/api/v1/admin/category-requests/{id}/reject"),
        };

        foreach (var (method, url) in routes)
        {
            var request = new HttpRequestMessage(method, url);
            if (method != HttpMethod.Get)
            {
                request.Content = JsonContent.Create(new { });
            }

            (await anonymous.SendAsync(request)).StatusCode.Should().Be(
                HttpStatusCode.Unauthorized, $"{method} {url} needs a session");
        }
    }

    [Fact]
    public async Task Another_users_real_notification_cannot_be_marked_read()
    {
        await using var host = new S2TestHost();
        var ownerEmail = Email("sweep.notify.owner");
        var (owner, ownerCsrf) = await CompanyTestSupport.SignInAsync(host, ownerEmail);
        var (intruder, intruderCsrf) = await CompanyTestSupport.SignInAsync(host, Email("sweep.notify.intruder"));
        var ownerUser = host.Identity.Users.Single(user => user.Email == ownerEmail);
        var notification = Notification.Create(ownerUser.Id, "Welcome", "أهلاً", "Welcome", "مرحباً", "Welcome", DateTimeOffset.UtcNow);
        host.Accounts.Notifications.Add(notification);

        var foreign = await CompanyTestSupport.PatchAsync(
            intruder, $"/api/v1/notifications/{notification.Id}/read", new { }, intruderCsrf);

        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound, "another user's real notification is indistinguishable from a missing one");
        notification.IsRead.Should().BeFalse("the foreign attempt changed nothing");

        var own = await CompanyTestSupport.PatchAsync(
            owner, $"/api/v1/notifications/{notification.Id}/read", new { }, ownerCsrf);
        own.StatusCode.Should().Be(HttpStatusCode.OK, "the owner still reaches the route");
    }

    [Fact]
    public async Task Another_user_cannot_complete_someone_elses_upload()
    {
        await using var host = new S2TestHost();
        var ownerEmail = Email("sweep.file.owner");
        var (owner, ownerCsrf) = await CompanyTestSupport.SignInAsync(host, ownerEmail);
        var (intruder, intruderCsrf) = await CompanyTestSupport.SignInAsync(host, Email("sweep.file.intruder"));
        var ownerUser = host.Identity.Users.Single(user => user.Email == ownerEmail);
        var asset = host.SeedCompanyDocumentFile(ownerUser.Id);

        var foreign = await S1TestHost.PostAsJsonAsync(
            intruder, $"/api/v1/files/uploads/{asset.Id}/complete",
            new { checksum = (string?)null, sizeBytes = asset.SizeBytes }, intruderCsrf);

        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound, "another user's asset looks missing");

        var own = await S1TestHost.PostAsJsonAsync(
            owner, $"/api/v1/files/uploads/{asset.Id}/complete",
            new { checksum = (string?)null, sizeBytes = asset.SizeBytes }, ownerCsrf);
        own.StatusCode.Should().Be(HttpStatusCode.OK, "the owner still reaches the route (already uploaded is idempotent)");
    }

    [Fact]
    public async Task Admin_company_routes_refuse_a_customer()
    {
        await using var host = new S2TestHost();
        var customerEmail = Email("sweep.admin.company");
        var (customer, csrf) = await CompanyTestSupport.SignInAsync(host, customerEmail);
        var customerUser = host.Identity.Users.Single(user => user.Email == customerEmail);

        (await customer.GetAsync("/api/v1/admin/companies")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden, "the company review list needs the admin capability");

        // A valid body, so the refusal is the permission check and not a validation error.
        var create = await S1TestHost.PostAsJsonAsync(customer, "/api/v1/admin/companies", new
        {
            nameAr = "شركة",
            nameEn = "Customer Company",
            companyTypeId = host.Companies.Types[0].Id,
            email = "sweep-contact@example.com",
            phone = "+201000000199",
            ownerUserId = customerUser.Id,
            skipApplication = false,
        }, csrf);
        create.StatusCode.Should().Be(HttpStatusCode.Forbidden, "creating a company draft needs the admin capability");
    }

    [Fact]
    public async Task Creating_a_settlement_is_an_admin_capability()
    {
        var (customer, csrf) = await _host.CustomerAsync(Email("sweep.admin.settlement"));
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/settlements")
        {
            Content = JsonContent.Create(new { }),
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);

        (await customer.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Another_customer_cannot_retry_or_submit_a_transfer_proof_for_someone_elses_payment()
    {
        var (_, _, company, _) = await S4TestSupport.VendorAsync(_host, Email("sweep.pay.seller"));
        var (_, _, offer) = _host.SeedOffer(company.Id, 25m, 5, "Sweep pay phone", $"SWP-{Guid.NewGuid():N}"[..18]);
        _host.SeedShippingRate();
        var (buyer, buyerCsrf) = await _host.CustomerAsync(Email("sweep.pay.buyer"));
        await S1TestHost.PostAsJsonAsync(buyer, "/api/v1/cart/items", new { offerId = offer.Id, quantity = 1 }, buyerCsrf);
        var confirm = new HttpRequestMessage(HttpMethod.Post, "/api/v1/checkout/confirm")
        {
            Content = JsonContent.Create(new { paymentMethod = "Cod", expectedGrandTotal = 25m }),
        };
        confirm.Headers.Add("X-CSRF-TOKEN", buyerCsrf);
        confirm.Headers.Add("Idempotency-Key", $"sweep-cod-{Guid.NewGuid():N}");
        var confirmed = await buyer.SendAsync(confirm);
        confirmed.StatusCode.Should().Be(HttpStatusCode.OK, await confirmed.Content.ReadAsStringAsync());
        var order = await S4TestSupport.ReadAsync<CheckoutConfirmationDto>(confirmed);

        var initiate = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments")
        {
            Content = JsonContent.Create(new { orderId = order.OrderId, method = "BankTransfer" }),
        };
        initiate.Headers.Add("X-CSRF-TOKEN", buyerCsrf);
        initiate.Headers.Add("Idempotency-Key", $"sweep-ini-{Guid.NewGuid():N}");
        var created = await buyer.SendAsync(initiate);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var payment = await S4TestSupport.ReadAsync<PaymentAttemptDto>(created);

        var (other, otherCsrf) = await _host.CustomerAsync(Email("sweep.pay.other"));

        var retry = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{payment.PaymentId}/retry")
        {
            Content = JsonContent.Create(new { method = "BankTransfer" }),
        };
        retry.Headers.Add("X-CSRF-TOKEN", otherCsrf);
        retry.Headers.Add("Idempotency-Key", $"sweep-retry-{Guid.NewGuid():N}");
        (await other.SendAsync(retry)).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "another customer's payment looks missing on retry");

        var proof = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{payment.PaymentId}/transfer-proof")
        {
            Content = JsonContent.Create(new
            {
                fileAssetId = (Guid?)null,
                transferReference = "REF-SWEEP-1",
                transferDate = "2026-12-20",
                declaredAmount = 25m,
                senderBankName = "Bank",
            }),
        };
        proof.Headers.Add("X-CSRF-TOKEN", otherCsrf);
        proof.Headers.Add("Idempotency-Key", $"sweep-proof-{Guid.NewGuid():N}");
        var foreignProof = await other.SendAsync(proof);
        foreignProof.StatusCode.Should().Be(HttpStatusCode.NotFound, "another customer's payment looks missing on a transfer proof");
        (await S4TestSupport.ErrorOf(foreignProof)).Code.Should().Be("NOT_FOUND");

        // The buyer still reaches the proof route; ownership is the only thing that changed for the other customer.
        var ownProof = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{payment.PaymentId}/transfer-proof")
        {
            Content = JsonContent.Create(new
            {
                fileAssetId = (Guid?)null,
                transferReference = "REF-SWEEP-2",
                transferDate = "2026-12-20",
                declaredAmount = 25m,
                senderBankName = "Bank",
            }),
        };
        ownProof.Headers.Add("X-CSRF-TOKEN", buyerCsrf);
        ownProof.Headers.Add("Idempotency-Key", $"sweep-ownproof-{Guid.NewGuid():N}");
        (await buyer.SendAsync(ownProof)).StatusCode.Should().Be(HttpStatusCode.Accepted);
    }
}
