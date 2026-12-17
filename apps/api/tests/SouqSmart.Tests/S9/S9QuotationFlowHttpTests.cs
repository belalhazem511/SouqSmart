using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S1;
using SouqSmart.Tests.S2;

namespace SouqSmart.Tests.S9;

/// <summary>
/// The full quotation flow at HTTP level on the real pipeline: create, edit, submit, two vendors,
/// privacy, compare, revision, stale accept 409, accept 201 with order snapshot, idempotent replay,
/// second accept 409, signed PDF (valid, tampered, expired, wrong owner), withdraw, cancel, PA-22.
/// </summary>
public sealed class S9QuotationFlowHttpTests
{
    [Fact]
    public async Task The_full_quotation_flow_works_and_keeps_vendor_privacy_and_response_equality()
    {
        using var host = new S9TestHost();
        var (propertyType, roomType, category) = S9Support.SeedReferenceData(host);
        var (customer, customerCsrf) = await S9Support.CustomerAsync(host, "s9.customer@example.com");
        var (vendorA, csrfA) = await S9Support.VendorAsync(host, "s9.vendor.a@example.com", "Vendor Alpha");
        var (vendorB, csrfB) = await S9Support.VendorAsync(host, "s9.vendor.b@example.com", "Vendor Beta");
        var companyA = host.Companies.Companies.Single(company => company.DisplayNameEn == "Vendor Alpha");
        var companyB = host.Companies.Companies.Single(company => company.DisplayNameEn == "Vendor Beta");

        // Create draft (response equals store).
        var (requestId, itemId, created) = await S9Support.CreateRequestAsync(host, customer, customerCsrf, propertyType.Id, roomType.Id, category.Id);
        created.GetProperty("summary").GetProperty("status").GetString().Should().Be("Draft");
        created.GetProperty("summary").GetProperty("reference").GetString().Should().StartWith("QR-");
        host.Quotations.Requests.Should().ContainSingle(row => row.Id == requestId && row.Status == QuotationRequestStatus.Draft);

        // GET returns the draft with an ETag; PATCH requires If-Match.
        var get = await customer.GetAsync($"/api/v1/quotations/{requestId}");
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        var etag = S9Http.Etag(get);
        etag.Should().NotBeNullOrWhiteSpace();

        var missingIfMatch = await S9Http.SendAsync(customer, HttpMethod.Patch, $"/api/v1/quotations/{requestId}",
            new { description = "updated" }, customerCsrf);
        missingIfMatch.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);

        var patched = await S9Http.SendAsync(customer, HttpMethod.Patch, $"/api/v1/quotations/{requestId}",
            new { description = "updated description" }, customerCsrf, ifMatch: etag);
        patched.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(patched)).GetProperty("description").GetString().Should().Be("updated description");
        host.Quotations.Requests.Single(row => row.Id == requestId).Description.Should().Be("updated description");

        // Submit opens to the two selected companies.
        var submit = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/submit",
            new { companyIds = new[] { companyA.Id, companyB.Id } }, customerCsrf);
        submit.StatusCode.Should().Be(HttpStatusCode.OK);
        var submitted = await S9Http.JsonAsync(submit);
        submitted.GetProperty("summary").GetProperty("status").GetString().Should().Be("Open");
        submitted.GetProperty("recipientCount").GetInt32().Should().Be(2);
        host.Quotations.Requests.Single(row => row.Id == requestId).Status.Should().Be(QuotationRequestStatus.Open);

        // Editing after submit is 409 QUOTATION_NOT_DRAFT.
        var editAfterSubmit = await S9Http.SendAsync(customer, HttpMethod.Patch, $"/api/v1/quotations/{requestId}",
            new { description = "too late" }, customerCsrf, ifMatch: etag);
        editAfterSubmit.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(editAfterSubmit)).Should().Be("QUOTATION_NOT_DRAFT");

        // Vendor A sees the assigned request, area only (no street, no customer contact).
        var vendorList = await vendorA.GetAsync("/api/v1/vendor/quotation-requests");
        vendorList.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(vendorList)).GetProperty("totalCount").GetInt32().Should().Be(1);
        var vendorDetail = await vendorA.GetAsync($"/api/v1/vendor/quotation-requests/{requestId}");
        vendorDetail.StatusCode.Should().Be(HttpStatusCode.OK);
        var vendorDetailText = await S9Http.TextAsync(vendorDetail);
        vendorDetailText.Should().NotContain("1 Secret Street").And.NotContain("secret note")
            .And.NotContain("s9.customer@example.com").And.NotContain("preferredContact").And.NotContain("\"phone\"");

        // Both vendors send offers.
        var validUntil = host.Clock.UtcNow.AddDays(5);
        var (offerA, etagA, _) = await S9Support.CreateOfferAsync(vendorA, csrfA, requestId, itemId, 120m, validUntil);
        var (offerBv1, etagB, _) = await S9Support.CreateOfferAsync(vendorB, csrfB, requestId, itemId, 100m, validUntil);
        host.Quotations.Offers.Single(row => row.Id == offerA).TotalAmount.Should().Be(120m);

        // Vendor A never sees vendor B's offer, price, version or name.
        var vendorADetail = await vendorA.GetAsync($"/api/v1/vendor/quotation-requests/{requestId}");
        var vendorAText = await S9Http.TextAsync(vendorADetail);
        vendorAText.Should().NotContain(offerBv1.ToString()).And.NotContain("Vendor Beta").And.NotContain("\"amount\":100");
        var vendorAList = await S9Http.TextAsync(await vendorA.GetAsync("/api/v1/vendor/quotation-requests"));
        vendorAList.Should().NotContain(offerBv1.ToString()).And.NotContain("Vendor Beta");

        // Customer lists offers and compares (compare marks Submitted -> Viewed).
        var offers = await customer.GetAsync($"/api/v1/quotations/{requestId}/offers");
        offers.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(offers)).GetProperty("totalCount").GetInt32().Should().Be(2);

        var compare = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/compare", new { }, customerCsrf);
        compare.StatusCode.Should().Be(HttpStatusCode.OK);
        var comparison = await S9Http.JsonAsync(compare);
        comparison.GetProperty("offers").GetArrayLength().Should().Be(2);
        comparison.GetProperty("cheapestOfferId").GetGuid().Should().Be(offerBv1);
        comparison.GetProperty("matrix")[0].GetProperty("cells").GetArrayLength().Should().Be(2);
        host.Quotations.Offers.Single(row => row.Id == offerBv1).Status.Should().Be(QuotationOfferStatus.Viewed);

        // Vendor B revises: version 2 supersedes version 1.
        var revise = await S9Http.SendAsync(vendorB, HttpMethod.Patch, $"/api/v1/vendor/quotation-offers/{offerBv1}",
            new { items = new[] { new { quotationItemId = itemId, unitPrice = 90m, quantity = 1 } } }, csrfB, ifMatch: etagB);
        revise.StatusCode.Should().Be(HttpStatusCode.OK);
        var revised = await S9Http.JsonAsync(revise);
        revised.GetProperty("version").GetInt32().Should().Be(2);
        var offerBv2 = revised.GetProperty("id").GetGuid();
        var etagBv2 = S9Http.Etag(revise);
        host.Quotations.Offers.Single(row => row.Id == offerBv1).Status.Should().Be(QuotationOfferStatus.Superseded);
        host.Quotations.Offers.Single(row => row.Id == offerBv2).Version.Should().Be(2);

        // Accepting the stale version (the version the customer saw) is 409 and creates nothing.
        var stale = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/accept-offer",
            new { offerId = offerBv2, offerVersion = 1, expectedTotal = new { amount = 90m, currency = "EGP" }, acceptTerms = true },
            customerCsrf, idempotencyKey: "stale-key");
        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(stale)).Should().Be("OFFER_NOT_LATEST");
        host.Orders.Orders.Should().BeEmpty();

        // Accepting version 2 creates ONE order with the quoted price snapshot.
        var acceptBody = new { offerId = offerBv2, offerVersion = 2, expectedTotal = new { amount = 90m, currency = "EGP" }, acceptTerms = true };
        var accept = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/accept-offer",
            acceptBody, customerCsrf, idempotencyKey: "accept-key");
        accept.StatusCode.Should().Be(HttpStatusCode.Created);
        var accepted = await S9Http.JsonAsync(accept);
        var orderId = accepted.GetProperty("orderId").GetGuid();
        accepted.GetProperty("status").GetString().Should().Be("PendingPayment");
        accepted.GetProperty("grandTotal").GetDecimal().Should().Be(90m);

        var order = host.Orders.Orders.Single(row => row.Id == orderId);
        order.GrandTotal.Should().Be(90m);
        host.Orders.Items.Where(item => item.OrderId == orderId).Should().OnlyContain(item => item.UnitPrice == 90m);
        host.Quotations.Offers.Single(row => row.Id == offerA).Status.Should().Be(QuotationOfferStatus.Superseded);
        host.Quotations.Requests.Single(row => row.Id == requestId).Status.Should().Be(QuotationRequestStatus.Converted);

        // Replay of the same key returns the identical 201; a second accept is 409.
        var replay = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/accept-offer",
            acceptBody, customerCsrf, idempotencyKey: "accept-key");
        replay.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S9Http.TextAsync(replay)).Should().Be(await S9Http.TextAsync(accept));
        host.Orders.Orders.Should().ContainSingle();

        var second = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/accept-offer",
            acceptBody, customerCsrf, idempotencyKey: "another-key");
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // An accepted quotation cannot be edited, resubmitted or cancelled.
        var convertedGet = await customer.GetAsync($"/api/v1/quotations/{requestId}");
        convertedGet.StatusCode.Should().Be(HttpStatusCode.OK);
        var editAccepted = await S9Http.SendAsync(customer, HttpMethod.Patch, $"/api/v1/quotations/{requestId}",
            new { description = "reopen" }, customerCsrf, ifMatch: S9Http.Etag(convertedGet));
        editAccepted.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(editAccepted)).Should().Be("QUOTATION_NOT_DRAFT");
        var submitAccepted = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/submit",
            new { companyIds = new[] { companyA.Id } }, customerCsrf);
        submitAccepted.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var cancelAccepted = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{requestId}/cancel",
            new { }, customerCsrf);
        cancelAccepted.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // PDF: link with session, stream with the signed token, tampered and expired fail, wrong owner 404.
        var linkResponse = await customer.GetAsync($"/api/v1/quotation-offers/{offerBv2}/pdf");
        linkResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var link = await S9Http.JsonAsync(linkResponse);
        var url = link.GetProperty("url").GetString()!;
        url.Should().Contain("token=");
        link.GetProperty("sizeBytes").GetInt64().Should().BeGreaterThan(100);

        using var anonymous = host.CreateClient();
        var pdf = await anonymous.GetAsync(url);
        pdf.StatusCode.Should().Be(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        var pdfBytes = await pdf.Content.ReadAsByteArrayAsync();
        var pdfText = Encoding.ASCII.GetString(pdfBytes);
        pdfText.Should().StartWith("%PDF-1.4").And.Contain("NOT A TAX INVOICE").And.Contain("Total: 90.00 EGP");
        pdfText.Should().NotContain("commission").And.NotContain("Commission").And.NotContain("Vendor Alpha")
            .And.NotContain("s9.customer@example.com").And.NotContain("1 Secret Street").And.NotContain("s9.vendor");

        var tamperedUrl = url[..^2] + (url.EndsWith("AA") ? "BB" : "AA");
        var tampered = await anonymous.GetAsync(tamperedUrl);
        tampered.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S9Http.ErrorCodeAsync(tampered)).Should().Be("QUOTATION_PDF_TOKEN_INVALID");

        var (otherCustomer, _) = await S9Support.CustomerAsync(host, "s9.other@example.com");
        var foreignLink = await otherCustomer.GetAsync($"/api/v1/quotation-offers/{offerBv2}/pdf");
        foreignLink.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var vendorALink = await vendorA.GetAsync($"/api/v1/quotation-offers/{offerBv2}/pdf");
        vendorALink.StatusCode.Should().Be(HttpStatusCode.NotFound);

        host.Clock.Advance(TimeSpan.FromMinutes(5));
        var expired = await anonymous.GetAsync(url);
        expired.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await S9Http.ErrorCodeAsync(expired)).Should().Be("QUOTATION_PDF_TOKEN_INVALID");
    }

    [Fact]
    public async Task Withdraw_cancel_and_admin_assignment_follow_the_status_machine()
    {
        using var host = new S9TestHost();
        var (propertyType, roomType, category) = S9Support.SeedReferenceData(host);
        var (customer, customerCsrf) = await S9Support.CustomerAsync(host, "s9.flow.customer@example.com");
        var (vendorA, csrfA) = await S9Support.VendorAsync(host, "s9.flow.a@example.com", "Flow Alpha");
        var (vendorB, csrfB) = await S9Support.VendorAsync(host, "s9.flow.b@example.com", "Flow Beta");
        var companyA = host.Companies.Companies.Single(company => company.DisplayNameEn == "Flow Alpha");
        var companyB = host.Companies.Companies.Single(company => company.DisplayNameEn == "Flow Beta");
        var validUntil = host.Clock.UtcNow.AddDays(5);

        // Withdraw is idempotent through PATCH { withdraw: true }.
        var (request1, item1, _) = await S9Support.CreateRequestAsync(host, customer, customerCsrf, propertyType.Id, roomType.Id, category.Id);
        await S9Support.SubmitAsync(customer, customerCsrf, request1, companyA.Id);
        var (offer1, etag1, _) = await S9Support.CreateOfferAsync(vendorA, csrfA, request1, item1, 80m, validUntil);
        var withdraw = await S9Http.SendAsync(vendorA, HttpMethod.Patch, $"/api/v1/vendor/quotation-offers/{offer1}",
            new { withdraw = true }, csrfA, ifMatch: etag1);
        withdraw.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(withdraw)).GetProperty("status").GetString().Should().Be("Withdrawn");
        var withdrawAgain = await S9Http.SendAsync(vendorA, HttpMethod.Patch, $"/api/v1/vendor/quotation-offers/{offer1}",
            new { withdraw = true }, csrfA, ifMatch: S9Http.Etag(withdraw));
        withdrawAgain.StatusCode.Should().Be(HttpStatusCode.OK);
        host.Quotations.Offers.Single(row => row.Id == offer1).Status.Should().Be(QuotationOfferStatus.Withdrawn);

        // Cancel declines open offers and is idempotent.
        var (request2, item2, _) = await S9Support.CreateRequestAsync(host, customer, customerCsrf, propertyType.Id, roomType.Id, category.Id);
        await S9Support.SubmitAsync(customer, customerCsrf, request2, companyA.Id);
        var (offer2, _, _) = await S9Support.CreateOfferAsync(vendorA, csrfA, request2, item2, 70m, validUntil);
        var cancel = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{request2}/cancel", new { reason = "changed" }, customerCsrf);
        cancel.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(cancel)).GetProperty("summary").GetProperty("status").GetString().Should().Be("Cancelled");
        host.Quotations.Offers.Single(row => row.Id == offer2).Status.Should().Be(QuotationOfferStatus.Declined);
        var cancelAgain = await S9Http.SendAsync(customer, HttpMethod.Post, $"/api/v1/quotations/{request2}/cancel", new { }, customerCsrf);
        cancelAgain.StatusCode.Should().Be(HttpStatusCode.OK);

        // PA-22: admin assignment opens a Submitted request; before assignment the vendor gets 404.
        var (request3, _, _) = await S9Support.CreateRequestAsync(host, customer, customerCsrf, propertyType.Id, roomType.Id, category.Id);
        var submitted = host.Quotations.Requests.Single(row => row.Id == request3);
        submitted.Submit(host.Clock.UtcNow.AddDays(5), host.Clock.UtcNow);
        (await vendorB.GetAsync($"/api/v1/vendor/quotation-requests/{request3}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var (admin, adminCsrf) = await CompanyTestSupport.SignInAdminAsync(host, "s9.admin@example.com");
        var assign = await S9Http.SendAsync(admin, HttpMethod.Post, $"/api/v1/admin/quotations/{request3}/assign",
            new { companyIds = new[] { companyB.Id } }, adminCsrf);
        assign.StatusCode.Should().Be(HttpStatusCode.OK);
        var assigned = await S9Http.JsonAsync(assign);
        assigned.GetProperty("summary").GetProperty("status").GetString().Should().Be("Open");
        assigned.GetProperty("recipientCount").GetInt32().Should().Be(1);
        (await vendorB.GetAsync($"/api/v1/vendor/quotation-requests/{request3}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await vendorA.GetAsync($"/api/v1/vendor/quotation-requests/{request3}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // A duplicate assignment answers consistently and leaves one recipient; the audit has an actor and a time.
        var assignAgain = await S9Http.SendAsync(admin, HttpMethod.Post, $"/api/v1/admin/quotations/{request3}/assign",
            new { companyIds = new[] { companyB.Id } }, adminCsrf);
        assignAgain.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(assignAgain)).GetProperty("recipientCount").GetInt32().Should().Be(1);
        host.Quotations.Recipients.Count(row => row.QuotationRequestId == request3).Should().Be(1);
        var audit = host.Quotations.Audits.Where(row => row.Action == "QuotationAssigned" && row.EntityId == request3.ToString()).ToList();
        audit.Should().NotBeEmpty();
        audit.Should().OnlyContain(row => row.ActorUserId != null && row.CreatedAt != default);

        // PA-22: an expired request whose status is still Submitted/Open cannot be assigned.
        var (request4, _, _) = await S9Support.CreateRequestAsync(host, customer, customerCsrf, propertyType.Id, roomType.Id, category.Id);
        host.Quotations.Requests.Single(row => row.Id == request4).Submit(host.Clock.UtcNow.AddMinutes(-1), host.Clock.UtcNow.AddMinutes(-5));
        var expiredAssign = await S9Http.SendAsync(admin, HttpMethod.Post, $"/api/v1/admin/quotations/{request4}/assign",
            new { companyIds = new[] { companyB.Id } }, adminCsrf);
        expiredAssign.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(expiredAssign)).Should().Be("QUOTATION_EXPIRED");
    }

    [Fact]
    public async Task Public_reference_data_is_anonymous_sorted_and_cached()
    {
        using var host = new S9TestHost();
        S9Support.SeedReferenceData(host);
        using var anonymous = host.CreateClient();

        var propertyTypes = await anonymous.GetAsync("/api/v1/property-types");
        propertyTypes.StatusCode.Should().Be(HttpStatusCode.OK);
        propertyTypes.Headers.CacheControl!.Public.Should().BeTrue();
        propertyTypes.Headers.CacheControl.MaxAge.Should().Be(TimeSpan.FromSeconds(300));
        var types = await S9Http.JsonAsync(propertyTypes);
        types.GetArrayLength().Should().Be(1);
        types[0].GetProperty("code").GetString().Should().Be("apartment");

        var roomTypes = await anonymous.GetAsync("/api/v1/room-types");
        roomTypes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(roomTypes))[0].GetProperty("code").GetString().Should().Be("kitchen");

        var badFilter = await anonymous.GetAsync($"/api/v1/room-types?propertyTypeId={Guid.NewGuid()}");
        badFilter.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(badFilter)).Should().Be("INVALID_FILTER");
    }
}
