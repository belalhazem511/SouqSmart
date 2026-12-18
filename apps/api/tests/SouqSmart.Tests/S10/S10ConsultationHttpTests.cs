using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SouqSmart.API.HostedServices;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S9;

namespace SouqSmart.Tests.S10;

public sealed class S10ConsultationHttpTests
{
    private static object Body(
        string topic = "Design",
        string channel = "Phone",
        string description = "Please advise on the living room design.",
        object[]? slots = null) => new
        {
            topic,
            description,
            preferredChannel = channel,
            preferredSlots = slots ?? new[]
            {
                S10Support.Window(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)), 10, 11),
            },
            contact = new { name = "Test Customer", phone = "+201234567890" },
        };

    [Fact]
    public async Task Create_returns_201_with_requested_detail_and_no_price_fields()
    {
        var host = new S10TestHost();
        var (customer, csrf, _, _) = await S10Support.CustomerAsync(host, "s10.cons.create@example.com");

        var (response, id, reference) = await S10Support.CreateConsultationAsync(customer, csrf, Body());
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var text = await S9Http.TextAsync(response);
        text.Should().NotContain("\"price\"").And.NotContain("\"currency\"").And.NotContain("\"amount\"");
        var json = JsonDocument.Parse(text).RootElement;
        json.GetProperty("id").GetString().Should().Be(id);
        json.GetProperty("reference").GetString().Should().Be(reference);
        reference.Should().StartWith("CR-");
        json.GetProperty("topic").GetString().Should().Be("Design");
        json.GetProperty("status").GetString().Should().Be("Requested");
        json.GetProperty("channel").GetString().Should().Be("Phone");
        json.GetProperty("preferredSlots").GetArrayLength().Should().Be(1);
        json.GetProperty("scheduledAt").ValueKind.Should().Be(JsonValueKind.Null);
        json.GetProperty("consultant").ValueKind.Should().Be(JsonValueKind.Null);
        json.GetProperty("history").GetArrayLength().Should().BeGreaterThan(0);
        json.GetProperty("canCancel").GetBoolean().Should().BeTrue();

        var list = await S9Http.JsonAsync(await customer.GetAsync("/api/v1/consultations"));
        list.GetProperty("totalCount").GetInt32().Should().Be(1);
        var summary = list.GetProperty("data")[0];
        summary.GetProperty("id").GetString().Should().Be(id);
        summary.GetProperty("reference").GetString().Should().Be(reference);
        summary.GetProperty("topic").GetString().Should().Be("Design");
        summary.GetProperty("status").GetString().Should().Be("Requested");
        summary.GetProperty("consultantName").ValueKind.Should().Be(JsonValueKind.Null);
        summary.GetProperty("canCancel").GetBoolean().Should().BeTrue();
        summary.TryGetProperty("description", out _).Should().BeFalse("list summaries stay minimal");
    }

    [Fact]
    public async Task Create_validates_fields_slots_and_attachment_ownership()
    {
        var host = new S10TestHost();
        var (customer, csrf, userId, _) = await S10Support.CustomerAsync(host, "s10.cons.validate@example.com");

        foreach (var bad in new object[]
        {
            Body(topic: "Nope"),
            Body(description: ""),
            Body(description: new string('x', 2001)),
            Body(channel: "CarrierPigeon"),
            Body(slots: Enumerable.Range(0, 6)
                .Select(index => S10Support.Window(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), 8 + index, 9 + index))
                .ToArray()),
            new { topic = "Design", description = "ok", preferredChannel = "Phone", contact = new { name = "", phone = "1" } },
        })
        {
            var response = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/consultations", bad, csrf);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await S9Http.ErrorCodeAsync(response)).Should().Be(ErrorCodes.ValidationError);
        }

        var backwards = await S9Http.SendAsync(
            customer, HttpMethod.Post, "/api/v1/consultations",
            new
            {
                topic = "Design",
                description = "ok",
                preferredChannel = "Phone",
                preferredSlots = new[] { new { date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), from = new TimeOnly(12, 0), to = new TimeOnly(11, 0) } },
                contact = new { name = "Test", phone = "+201000000000" },
            }, csrf);
        backwards.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var foreignAttachment = await S9Http.SendAsync(
            customer, HttpMethod.Post, "/api/v1/consultations",
            new
            {
                topic = "Design",
                description = "ok",
                preferredChannel = "Phone",
                contact = new { name = "Test", phone = "+201000000000" },
                attachmentFileAssetIds = new[] { Guid.NewGuid() },
            }, csrf);
        foreignAttachment.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var owned = host.SeedOwnedFile(userId, "ConsultationAttachment");
        var withAttachment = await S9Http.SendAsync(
            customer, HttpMethod.Post, "/api/v1/consultations",
            new
            {
                topic = "Design",
                description = "ok",
                preferredChannel = "Phone",
                contact = new { name = "Test", phone = "+201000000000" },
                attachmentFileAssetIds = new[] { owned.Id },
            }, csrf);
        withAttachment.StatusCode.Should().Be(HttpStatusCode.Created);
        var detail = await S9Http.JsonAsync(withAttachment);
        detail.GetProperty("attachments").GetArrayLength().Should().Be(1);
        detail.GetProperty("attachments")[0].GetProperty("id").GetGuid().Should().Be(owned.Id);
    }

    [Fact]
    public async Task Disabled_channel_answers_403_and_unapproved_paid_feature_answers_policy_tbd()
    {
        var host = new S10TestHost();
        var (customer, csrf, _, _) = await S10Support.CustomerAsync(host, "s10.cons.channel@example.com");

        var video = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/consultations", Body(channel: "Video"), csrf);
        video.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S9Http.ErrorCodeAsync(video)).Should().Be(ErrorCodes.FeatureDisabled);

        using var paidHost = new S10PaidConsultationHost();
        var (paidCustomer, paidCsrf, _, _) = await S10Support.CustomerAsync(paidHost, "s10.cons.paid@example.com");
        var paid = await S9Http.SendAsync(paidCustomer, HttpMethod.Post, "/api/v1/consultations", Body(), paidCsrf);
        paid.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await S9Http.ErrorCodeAsync(paid)).Should().Be(ErrorCodes.PolicyTbd);
        paidHost.Consultations.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Duplicate_open_request_within_window_answers_409_with_existing_id_then_accepts_after_window()
    {
        var host = new S10TestHost();
        var (customer, csrf, _, _) = await S10Support.CustomerAsync(host, "s10.cons.dup@example.com");

        var (first, firstId, _) = await S10Support.CreateConsultationAsync(customer, csrf, Body(topic: "Design"));
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var duplicate = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/consultations", Body(topic: "Design"), csrf);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(duplicate)).Should().Be(ErrorCodes.Conflict);
        (await S9Http.JsonAsync(duplicate)).GetProperty("detail").GetString().Should().Be(firstId);
        host.Consultations.Requests.Should().HaveCount(1);

        // A different topic is not a duplicate.
        var otherTopic = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/consultations", Body(topic: "Installation"), csrf);
        otherTopic.StatusCode.Should().Be(HttpStatusCode.Created);

        // The window is config-driven: after 300s the same topic is accepted again.
        host.Clock.Advance(TimeSpan.FromMinutes(6));
        var later = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/consultations", Body(topic: "Design"), csrf);
        later.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Detail_reveals_consultant_phone_only_from_scheduled_and_hides_internal_notes()
    {
        var host = new S10TestHost();
        var (customer, csrf, _, _) = await S10Support.CustomerAsync(host, "s10.cons.detail@example.com");
        var (assigned, assignedCsrf, assignedUserId, _) = await S10Support.CustomerAsync(host, "s10.cons.consultant@example.com");
        host.Identity.Users.Single(user => user.Id == assignedUserId)
            .UpdateProfile("Consultant", "One", "+201111222333", "en", host.Clock.UtcNow);
        var (other, _, _, _) = await S10Support.CustomerAsync(host, "s10.cons.other@example.com");
        var (admin, adminCsrf, _) = await S10Support.AdminAsync(host, "s10.cons.admin@example.com");

        var (created, id, _) = await S10Support.CreateConsultationAsync(customer, csrf, Body());
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var row = host.Consultations.Requests.Single(request => request.Id == Guid.Parse(id!));
        row.SetInternalNotes("internal secret only staff may see");
        row.SetVisibleNotes("visible note ar", "visible note");
        var beforeSchedule = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

        // Not scheduled -> no phone even when assigned; internal notes never returned.
        var beforeDetail = await S9Http.JsonAsync(await customer.GetAsync($"/api/v1/consultations/{id}"));
        beforeDetail.GetProperty("status").GetString().Should().Be("Requested");
        beforeDetail.GetProperty("consultant").ValueKind.Should().Be(JsonValueKind.Null);
        (await S9Http.TextAsync(await customer.GetAsync($"/api/v1/consultations/{id}"))).Should().NotContain("internal secret only staff may see");

        row.Schedule(assignedUserId, beforeSchedule, host.Clock.UtcNow);

        var detail = await S9Http.JsonAsync(await customer.GetAsync($"/api/v1/consultations/{id}"));
        detail.GetProperty("status").GetString().Should().Be("Scheduled");
        detail.GetProperty("scheduledAt").GetDateTimeOffset().Should().Be(beforeSchedule);
        detail.GetProperty("consultant").GetProperty("displayName").GetString().Should().NotBeNullOrWhiteSpace();
        detail.GetProperty("consultant").GetProperty("phone").GetString().Should().Be("+201111222333");
        detail.GetProperty("notesAr").GetString().Should().Be("visible note ar");
        detail.GetProperty("notesEn").GetString().Should().Be("visible note");
        detail.TryGetProperty("notes", out _).Should().BeFalse();
        var raw = await S9Http.TextAsync(await customer.GetAsync($"/api/v1/consultations/{id}"));
        raw.Should().NotContain("internal secret only staff may see");

        // The assigned user reads it; another customer gets 404; admin reads it.
        (await assigned.GetAsync($"/api/v1/consultations/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await other.GetAsync($"/api/v1/consultations/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.GetAsync($"/api/v1/consultations/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // A Requested row with internal notes hides them from every caller.
        var requested = await S9Http.SendAsync(customer, HttpMethod.Post, "/api/v1/consultations", Body(topic: "ProductSelection"), csrf);
        requested.StatusCode.Should().Be(HttpStatusCode.Created);
        var requestedId = (await S9Http.JsonAsync(requested)).GetProperty("id").GetString();
        var requestedRow = host.Consultations.Requests.Single(request => request.Id == Guid.Parse(requestedId!));
        requestedRow.SetInternalNotes("hidden internal");
        var requestedRowDetail = await S9Http.JsonAsync(await customer.GetAsync($"/api/v1/consultations/{requestedId}"));
        requestedRowDetail.GetProperty("consultant").ValueKind.Should().Be(JsonValueKind.Null);
        (await S9Http.TextAsync(await customer.GetAsync($"/api/v1/consultations/{requestedId}"))).Should().NotContain("hidden internal");

        // Unused detail variables keep the fixture honest.
        _ = adminCsrf;
        _ = assignedCsrf;
    }

    [Fact]
    public async Task List_filters_sorts_pages_and_validates_query()
    {
        var host = new S10TestHost();
        var (customer, csrf, _, _) = await S10Support.CustomerAsync(host, "s10.cons.list@example.com");

        var (first, firstId, _) = await S10Support.CreateConsultationAsync(customer, csrf, Body(topic: "Design"));
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var (second, secondId, _) = await S10Support.CreateConsultationAsync(customer, csrf, Body(topic: "Other"));
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var defaultPage = await S9Http.JsonAsync(await customer.GetAsync("/api/v1/consultations"));
        defaultPage.GetProperty("totalCount").GetInt32().Should().Be(2);
        defaultPage.GetProperty("data")[0].GetProperty("id").GetString().Should().Be(secondId);
        defaultPage.GetProperty("data")[1].GetProperty("id").GetString().Should().Be(firstId);

        var ascending = await S9Http.JsonAsync(await customer.GetAsync("/api/v1/consultations?sort=requestedAt"));
        ascending.GetProperty("data")[0].GetProperty("id").GetString().Should().Be(firstId);

        var paged = await S9Http.JsonAsync(await customer.GetAsync("/api/v1/consultations?pageIndex=2&pageSize=1"));
        paged.GetProperty("data").GetArrayLength().Should().Be(1);
        paged.GetProperty("data")[0].GetProperty("id").GetString().Should().Be(firstId);

        var filtered = await S9Http.JsonAsync(await customer.GetAsync("/api/v1/consultations?status=Requested"));
        filtered.GetProperty("totalCount").GetInt32().Should().Be(2);
        var empty = await S9Http.JsonAsync(await customer.GetAsync("/api/v1/consultations?status=Expired"));
        empty.GetProperty("totalCount").GetInt32().Should().Be(0);

        (await S9Http.ErrorCodeAsync(await customer.GetAsync("/api/v1/consultations?status=Nope"))).Should().Be(ErrorCodes.InvalidFilter);
        (await S9Http.ErrorCodeAsync(await customer.GetAsync("/api/v1/consultations?sort=nope"))).Should().Be(ErrorCodes.InvalidSort);
        (await customer.GetAsync("/api/v1/consultations?pageSize=101")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await customer.GetAsync("/api/v1/consultations?createdFrom=2026-12-20T10:00:00Z&createdTo=2026-12-19T10:00:00Z"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Expiry_sweep_through_real_di_expires_old_requested_only_and_is_retry_safe()
    {
        var host = new S10TestHost();
        var (customer, csrf, _, _) = await S10Support.CustomerAsync(host, "s10.cons.expiry@example.com");

        var (old, oldId, _) = await S10Support.CreateConsultationAsync(customer, csrf, Body(topic: "Design"));
        old.StatusCode.Should().Be(HttpStatusCode.Created);

        // Scheduled before expiry: the sweep must not touch it.
        host.Clock.Advance(TimeSpan.FromMinutes(10));
        var (kept, keptId, _) = await S10Support.CreateConsultationAsync(customer, csrf, Body(topic: "Installation"));
        kept.StatusCode.Should().Be(HttpStatusCode.Created);
        var keptRow = host.Consultations.Requests.Single(row => row.Id == Guid.Parse(keptId!));
        var consultant = (await S10Support.CustomerAsync(host, "s10.cons.expiry.consultant@example.com")).ProfileId;
        var consultantUserId = host.Identity.Profiles.Single(profile => profile.Id == consultant).UserId;
        keptRow.Schedule(consultantUserId, host.Clock.UtcNow.AddDays(1), host.Clock.UtcNow);

        // Not yet due.
        var sweep = host.Services.GetServices<IHostedService>().OfType<ConsultationExpiryService>().Single();
        var early = await sweep.RunOnceAsync(CancellationToken.None);
        early.Expired.Should().Be(0);

        // Advance beyond the 1440-minute window: only the requested row expires.
        host.Clock.Advance(TimeSpan.FromMinutes(1441));
        var result = await sweep.RunOnceAsync(CancellationToken.None);
        result.Expired.Should().Be(1);
        result.Failures.Should().Be(0);

        var expiredRow = host.Consultations.Requests.Single(row => row.Id == Guid.Parse(oldId!));
        expiredRow.Status.Should().Be(ConsultationRequestStatus.Expired);
        keptRow.Status.Should().Be(ConsultationRequestStatus.Scheduled);
        host.Consultations.Audits.Should().Contain(audit => audit.Action == "ConsultationExpired" && audit.EntityId == oldId);
        host.Consultations.Notifications.Should().Contain(notification =>
            notification.UserId == expiredRow.CustomerUserId && notification.TitleEn == "Consultation request expired");

        // A retry changes nothing.
        var retry = await sweep.RunOnceAsync(CancellationToken.None);
        retry.Expired.Should().Be(0);
        host.Consultations.Audits.Count(audit => audit.Action == "ConsultationExpired").Should().Be(1);

        var detail = await S9Http.JsonAsync(await customer.GetAsync($"/api/v1/consultations/{oldId}"));
        detail.GetProperty("status").GetString().Should().Be("Expired");
        detail.GetProperty("canCancel").GetBoolean().Should().BeFalse();
    }
}
