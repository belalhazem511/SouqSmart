using System.Net;
using System.Text.Json;
using FluentAssertions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;
using SouqSmart.Tests.S2;
using SouqSmart.Tests.S9;

namespace SouqSmart.Tests.S10;

public sealed class S10InstallationHttpTests
{
    private static async Task<(S10TestHost Host, HttpClient Customer, string CustomerCsrf, Guid CustomerId, InstallationSeed Order, ProviderSeed Provider, HttpClient Admin, string AdminCsrf)>
        BuildAsync(string emailPrefix = "s10.inst")
    {
        var host = new S10TestHost();
        var (customer, csrf, customerId, profileId) = await S10Support.CustomerAsync(host, $"{emailPrefix}.customer@example.com");
        var (admin, adminCsrf, _) = await S10Support.AdminAsync(host, $"{emailPrefix}.admin@example.com");
        var provider = await S10Support.ProviderAsync(host, $"{emailPrefix}.provider@example.com", "Install Co");
        var order = S10Support.SeedDeliveredOrder(host, customerId, profileId, Guid.NewGuid());
        return (host, customer, csrf, customerId, order, provider, admin, adminCsrf);
    }

    private static async Task<string> ErrorDetailAsync(HttpResponseMessage response)
    {
        var json = await S9Http.JsonAsync(response);
        if (json.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
        {
            json = error;
        }
        return json.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String
            ? detail.GetString() ?? string.Empty
            : string.Empty;
    }

    [Fact]
    public async Task Create_returns_201_then_200_for_same_open_item_set_and_exposes_detail_and_list()
    {
        var f = await BuildAsync("s10.inst.create");
        var date = S10Support.WorkingDate(f.Host);

        var (created, requestId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdJson = await S9Http.JsonAsync(created);
        createdJson.GetProperty("id").GetGuid().Should().Be(requestId);
        createdJson.GetProperty("reference").GetString().Should().StartWith("IR-");
        createdJson.GetProperty("status").GetString().Should().Be("Requested");
        createdJson.GetProperty("order").GetProperty("id").GetGuid().Should().Be(f.Order.OrderId);
        createdJson.GetProperty("order").GetProperty("orderNumber").GetString().Should().NotBeNullOrWhiteSpace();
        createdJson.GetProperty("items").GetArrayLength().Should().Be(1);
        createdJson.GetProperty("address").GetProperty("city").GetString().Should().Be("Cairo");
        createdJson.GetProperty("contact").GetProperty("name").GetString().Should().Be("Test Customer");
        createdJson.GetProperty("appointments").GetArrayLength().Should().Be(0);
        createdJson.GetProperty("evidence").GetArrayLength().Should().Be(0);
        createdJson.GetProperty("history").GetArrayLength().Should().BeGreaterThan(0);
        createdJson.GetProperty("allowedActions").GetArrayLength().Should().Be(0);
        createdJson.TryGetProperty("price", out _).Should().BeFalse("OD-05 keeps installation pricing out of the API");
        (await S9Http.TextAsync(created)).Should().NotContain("\"price\"").And.NotContain("\"currency\"");

        // Same item set replayed while open: 200 with the existing row, not a second create.
        var replay = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date), f.CustomerCsrf);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(replay)).GetProperty("id").GetGuid().Should().Be(requestId);
        f.Host.Installations.Requests.Should().HaveCount(1);

        // Customer list summary shape.
        var list = await f.Customer.GetAsync("/api/v1/installations");
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        var listJson = await S9Http.JsonAsync(list);
        listJson.GetProperty("totalCount").GetInt32().Should().Be(1);
        var summary = listJson.GetProperty("data")[0];
        summary.GetProperty("id").GetGuid().Should().Be(requestId);
        summary.GetProperty("reference").GetString().Should().StartWith("IR-");
        summary.GetProperty("status").GetString().Should().Be("Requested");
        summary.GetProperty("productSummary").GetString().Should().Contain("Installed appliance");
        summary.GetProperty("city").GetString().Should().Be("Cairo");
        summary.GetProperty("appointment").ValueKind.Should().Be(JsonValueKind.Null);
        summary.GetProperty("canReschedule").GetBoolean().Should().BeFalse();
        summary.GetProperty("canConfirm").GetBoolean().Should().BeFalse();

        // Another customer does not see it.
        var (other, _, _, _) = await S10Support.CustomerAsync(f.Host, "s10.inst.create.other@example.com");
        var otherList = await S9Http.JsonAsync(await other.GetAsync("/api/v1/installations"));
        otherList.GetProperty("totalCount").GetInt32().Should().Be(0);
        (await other.GetAsync($"/api/v1/installations/{requestId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_validates_delivery_ownership_windows_and_area_coverage()
    {
        var f = await BuildAsync("s10.inst.validate");
        var date = S10Support.WorkingDate(f.Host);

        // Undelivered vendor order.
        var shipped = S10Support.SeedDeliveredOrder(f.Host, f.CustomerId, f.Order.CustomerProfileId, Guid.NewGuid(), "Shipped appliance", delivered: false);
        var shippedResponse = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(shipped, date), f.CustomerCsrf);
        shippedResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(shippedResponse)).Should().Be(ErrorCodes.IllegalStateTransition);

        // Item from another order / unknown item.
        var foreignItem = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date, [Guid.NewGuid()]), f.CustomerCsrf);
        foreignItem.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Validation: missing window, from >= to, outside working hours, mixed addressId+inline.
        var noWindows = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            new
            {
                orderId = f.Order.OrderId,
                orderItemIds = new[] { f.Order.ItemAId },
                address = new { label = "Home", recipientName = "Test", phone = "+201000000000", governorate = "Cairo", city = "Cairo", streetLine1 = "1 Street" },
                preferredWindows = Array.Empty<object>(),
                contact = new { name = "Test", phone = "+201000000000" },
            }, f.CustomerCsrf);
        noWindows.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(noWindows)).Should().Be(ErrorCodes.ValidationError);

        var backwardsWindow = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date, window: new { date, from = new TimeOnly(12, 0), to = new TimeOnly(11, 0) }),
            f.CustomerCsrf);
        backwardsWindow.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var outsideHours = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date, window: S10Support.Window(date, 6, 7)),
            f.CustomerCsrf);
        outsideHours.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(outsideHours)).Should().Be(ErrorCodes.AppointmentSlotUnavailable);

        var bothAddresses = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            new
            {
                orderId = f.Order.OrderId,
                orderItemIds = new[] { f.Order.ItemAId },
                addressId = Guid.NewGuid(),
                address = new { label = "Home", recipientName = "Test", phone = "+201000000000", governorate = "Cairo", city = "Cairo", streetLine1 = "1 Street" },
                preferredWindows = new[] { S10Support.Window(date) },
                contact = new { name = "Test", phone = "+201000000000" },
            }, f.CustomerCsrf);
        bothAddresses.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Address coverage: Aswan has no service area and no covering provider.
        var uncovered = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date, city: "Aswan", governorate: "Aswan"),
            f.CustomerCsrf);
        uncovered.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(uncovered)).Should().Be(ErrorCodes.AreaNotCovered);

        f.Host.Installations.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_reports_provider_not_available_with_city_and_governorate_detail()
    {
        var host = new S10TestHost();
        var (customer, csrf, customerId, profileId) = await S10Support.CustomerAsync(host, "s10.inst.noprovider@example.com");
        var order = S10Support.SeedDeliveredOrder(host, customerId, profileId, Guid.NewGuid());
        S10Support.SeedArea(host, Guid.NewGuid());
        // A pending provider does not count.
        await S10Support.ProviderAsync(host, "s10.inst.pending@example.com", "Pending Co", approved: false);

        var response = await S9Http.SendAsync(
            customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(order, S10Support.WorkingDate(host)), csrf);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(response)).Should().Be(ErrorCodes.ProviderNotAvailable);
        (await ErrorDetailAsync(response)).Should().Be("Cairo, Cairo");
    }

    [Fact]
    public async Task Create_can_use_an_owned_address_id_and_rejects_a_foreign_address()
    {
        var f = await BuildAsync("s10.inst.address");
        var address = Address.Create(
            f.Order.CustomerProfileId, "Home", "Test Customer", "+201000000000", "Cairo", "Cairo", "1 Street", f.Host.Clock.UtcNow);
        f.Host.Accounts.Addresses.Add(address);

        var response = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            new
            {
                orderId = f.Order.OrderId,
                orderItemIds = new[] { f.Order.ItemAId },
                addressId = address.Id,
                preferredWindows = new[] { S10Support.Window(S10Support.WorkingDate(f.Host)) },
                contact = new { name = "Test Customer", phone = "+201000000000" },
            }, f.CustomerCsrf);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await S9Http.JsonAsync(response);
        json.GetProperty("address").GetProperty("streetLine1").GetString().Should().Be("1 Street");

        var (other, otherCsrf, _, otherProfileId) = await S10Support.CustomerAsync(f.Host, "s10.inst.address.other@example.com");
        var otherOrder = S10Support.SeedDeliveredOrder(f.Host, f.Host.Identity.Users.Single(u => u.Email == "s10.inst.address.other@example.com").Id, otherProfileId, Guid.NewGuid());
        var foreign = await S9Http.SendAsync(
            other, HttpMethod.Post, "/api/v1/installations",
            new
            {
                orderId = otherOrder.OrderId,
                orderItemIds = new[] { otherOrder.ItemAId },
                addressId = address.Id,
                preferredWindows = new[] { S10Support.Window(S10Support.WorkingDate(f.Host)) },
                contact = new { name = "Other", phone = "+201000000001" },
            }, otherCsrf);
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Admin_assign_schedules_the_request_and_reveals_provider_phone_from_scheduled_on()
    {
        var f = await BuildAsync("s10.inst.assign");
        var (created, requestId, _) = await S10Support.CreateInstallationAsync(
            f.Host, f.Customer, f.CustomerCsrf, f.Order, S10Support.WorkingDate(f.Host));
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var before = await S9Http.JsonAsync(created);
        before.GetProperty("allowedActions").EnumerateArray().Select(item => item.GetString()).Should().NotContain("reschedule");

        // Admin queue lists it and filters by status.
        var queue = await S9Http.JsonAsync(await f.Admin.GetAsync("/api/v1/admin/installations?status=Requested&sort=-requestedAt"));
        queue.GetProperty("totalCount").GetInt32().Should().Be(1);
        queue.GetProperty("data")[0].GetProperty("id").GetGuid().Should().Be(requestId);

        var assign = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId);
        assign.StatusCode.Should().Be(HttpStatusCode.OK);
        var assigned = await S9Http.JsonAsync(assign);
        assigned.GetProperty("status").GetString().Should().Be("Scheduled");
        assigned.GetProperty("appointments").GetArrayLength().Should().Be(1);
        var appointment = assigned.GetProperty("appointments")[0];
        appointment.GetProperty("status").GetString().Should().Be("Scheduled");
        appointment.GetProperty("provider").GetProperty("phone").GetString().Should().Be("+201111111111");

        // Customer sees the assigned provider's phone only once the visit is scheduled.
        var detail = await S9Http.JsonAsync(await f.Customer.GetAsync($"/api/v1/installations/{requestId}"));
        detail.GetProperty("appointments")[0].GetProperty("provider").GetProperty("phone").GetString()
            .Should().Be("+201111111111");
        detail.GetProperty("allowedActions").EnumerateArray().Select(item => item.GetString())
            .Should().Contain("reschedule").And.NotContain("confirm");

        // Provider list is scoped to the assigned provider.
        var providerList = await S9Http.JsonAsync(await f.Provider.Client.GetAsync("/api/v1/provider/installations"));
        providerList.GetProperty("totalCount").GetInt32().Should().Be(1);
        providerList.GetProperty("data")[0].GetProperty("id").GetGuid().Should().Be(requestId);

        // Assigning an unapproved provider is refused.
        var pending = await S10Support.ProviderAsync(f.Host, "s10.inst.assign.pending@example.com", "Pending Co", approved: false);
        var unapproved = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/admin/installations/{requestId}/assign",
            new { serviceProviderId = pending.ProviderId }, f.CustomerCsrf);
        unapproved.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // A second request assigned to an unapproved provider (via admin) answers 409 PROVIDER_NOT_AVAILABLE.
        var secondOrder = S10Support.SeedDeliveredOrder(f.Host, f.Order.ItemAId == Guid.Empty ? Guid.NewGuid() : f.Host.Identity.Users.Single(u => u.Email == "s10.inst.assign.customer@example.com").Id, f.Order.CustomerProfileId, Guid.NewGuid(), "Second appliance");
        var (secondCreated, secondId, _) = await S10Support.CreateInstallationAsync(
            f.Host, f.Customer, f.CustomerCsrf, secondOrder, S10Support.WorkingDate(f.Host));
        secondCreated.StatusCode.Should().Be(HttpStatusCode.Created);
        // The original request uses provider A and occupies its default window (9-11). Give the
        // second order a non-overlapping window so create does not clash.
        // (Create does not check capacity; assign does.)
        var pendingAssign = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, secondId, pending.ProviderId);
        pendingAssign.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(pendingAssign)).Should().Be(ErrorCodes.ProviderNotAvailable);

        // Provider outside the address's coverage: Aswan-only provider cannot take a Cairo request.
        var aswanProvider = await S10Support.ProviderAsync(f.Host, "s10.inst.assign.aswan@example.com", "Aswan Co", governorate: "Aswan", city: "Aswan");
        var notCovering = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, secondId, aswanProvider.ProviderId);
        notCovering.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(notCovering)).Should().Be(ErrorCodes.ProviderNotAvailable);
        (await ErrorDetailAsync(notCovering)).Should().Be("Cairo, Cairo");
    }

    [Fact]
    public async Task Assign_reuses_a_pending_requested_appointment_and_enforces_slot_capacity()
    {
        var f = await BuildAsync("s10.inst.assignreuse");
        var date = S10Support.WorkingDate(f.Host);
        var window2 = new { date, from = new TimeOnly(12, 0), to = new TimeOnly(14, 0) };
        var window3 = new { date, from = new TimeOnly(14, 0), to = new TimeOnly(16, 0) };

        var (created, requestId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId)).StatusCode
            .Should().Be(HttpStatusCode.OK);

        // Reschedule creates a Requested appointment and returns the request to Assigned.
        var reschedule = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule",
            new { preferredWindows = new[] { window2 }, reason = "Need a later slot" }, f.CustomerCsrf);
        reschedule.StatusCode.Should().Be(HttpStatusCode.OK);
        var afterReschedule = await S9Http.JsonAsync(reschedule);
        afterReschedule.GetProperty("status").GetString().Should().Be("Assigned");
        afterReschedule.GetProperty("appointments").GetArrayLength().Should().Be(2);
        afterReschedule.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("Rescheduled");
        afterReschedule.GetProperty("appointments")[1].GetProperty("status").GetString().Should().Be("Requested");

        // Assigning the provider to the existing Requested appointment reuses it (no third row).
        var reassigned = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId);
        reassigned.StatusCode.Should().Be(HttpStatusCode.OK);
        var reassignedJson = await S9Http.JsonAsync(reassigned);
        reassignedJson.GetProperty("status").GetString().Should().Be("Scheduled");
        reassignedJson.GetProperty("appointments").GetArrayLength().Should().Be(2);
        reassignedJson.GetProperty("appointments")[1].GetProperty("status").GetString().Should().Be("Scheduled");
        f.Host.Installations.Appointments.Should().HaveCount(2);

        // Capacity: a Requested appointment whose window is already occupied by the same provider.
        var seedOrder2 = S10Support.SeedDeliveredOrder(f.Host, f.Host.Identity.Users.Single(u => u.Email == "s10.inst.assignreuse.customer@example.com").Id, f.Order.CustomerProfileId, Guid.NewGuid(), "Third appliance");
        var (c3, request3Id, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, seedOrder2, date);
        c3.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, request3Id, f.Provider.ProviderId)).StatusCode.Should().Be(HttpStatusCode.OK);
        var reschedule3 = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{request3Id}/reschedule",
            new { preferredWindows = new[] { window3 }, reason = "Move to afternoon" }, f.CustomerCsrf);
        reschedule3.StatusCode.Should().Be(HttpStatusCode.OK);

        // Seed an overlapping scheduled appointment on another request of the same provider.
        var now = f.Host.Clock.UtcNow;
        var start3 = new DateTimeOffset(date.ToDateTime(new TimeOnly(14, 0)), TimeSpan.Zero);
        var end3 = new DateTimeOffset(date.ToDateTime(new TimeOnly(16, 0)), TimeSpan.Zero);
        var blocker = InstallationAppointment.Create(
            Guid.NewGuid(), f.Provider.ProviderId, start3, end3, InstallationAppointmentStatus.Scheduled, now);
        f.Host.Installations.Appointments.Add(blocker);

        var conflict = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, request3Id, f.Provider.ProviderId);
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(conflict)).Should().Be(ErrorCodes.AppointmentSlotUnavailable);
    }

    [Fact]
    public async Task Assign_with_explicit_time_validates_the_range_and_working_hours()
    {
        var f = await BuildAsync("s10.inst.assignexplicit");
        var date = S10Support.WorkingDate(f.Host);
        var (created, requestId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var start = new DateTimeOffset(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var end = new DateTimeOffset(date.ToDateTime(new TimeOnly(14, 0)), TimeSpan.Zero);

        var badRange = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId, start, start);
        badRange.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var outside = await S10Support.AssignAsync(
            f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId,
            new DateTimeOffset(date.ToDateTime(new TimeOnly(6, 0)), TimeSpan.Zero),
            new DateTimeOffset(date.ToDateTime(new TimeOnly(7, 0)), TimeSpan.Zero));
        outside.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(outside)).Should().Be(ErrorCodes.AppointmentSlotUnavailable);

        var ok = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId, start, end);
        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await S9Http.JsonAsync(ok);
        json.GetProperty("status").GetString().Should().Be("Scheduled");
        json.GetProperty("appointments")[0].GetProperty("scheduledAt").GetDateTimeOffset().Should().Be(start);
    }

    [Fact]
    public async Task Reschedule_keeps_old_rows_and_blocks_duplicate_windows_and_occupied_slots()
    {
        var f = await BuildAsync("s10.inst.reschedule");
        var date = S10Support.WorkingDate(f.Host);
        var (created, requestId, appointmentId) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        appointmentId.Should().Be(Guid.Empty, "no appointment exists before assignment");
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId)).StatusCode
            .Should().Be(HttpStatusCode.OK);
        var initial = await S9Http.JsonAsync(await f.Customer.GetAsync($"/api/v1/installations/{requestId}"));
        var oldAppointmentId = initial.GetProperty("appointments")[0].GetProperty("id").GetGuid();

        // Missing reason / bad window.
        var noReason = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(date, 12, 14) }, reason = "" }, f.CustomerCsrf);
        noReason.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // First reschedule succeeds: old row Rescheduled, new row Requested, request Assigned.
        var first = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(date, 12, 14) }, reason = "Car repair" }, f.CustomerCsrf);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var firstJson = await S9Http.JsonAsync(first);
        firstJson.GetProperty("status").GetString().Should().Be("Assigned");
        firstJson.GetProperty("appointments").GetArrayLength().Should().Be(2);
        firstJson.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("Rescheduled");
        var latestId = firstJson.GetProperty("appointments")[1].GetProperty("id").GetGuid();
        latestId.Should().NotBe(oldAppointmentId);

        // Identical Requested window inside the duplicate window: 409 CONFLICT, detail = latest id.
        var duplicate = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(date, 12, 14) }, reason = "Car repair" }, f.CustomerCsrf);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(duplicate)).Should().Be(ErrorCodes.Conflict);
        (await ErrorDetailAsync(duplicate)).Should().Be(latestId.ToString());
        f.Host.Installations.Appointments.Should().HaveCount(2);

        // After the duplicate window elapses the same window is accepted again.
        f.Host.Clock.Advance(TimeSpan.FromMinutes(2));
        var afterWindow = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(date, 12, 14) }, reason = "Car repair" }, f.CustomerCsrf);
        afterWindow.StatusCode.Should().Be(HttpStatusCode.OK);
        f.Host.Installations.Appointments.Should().HaveCount(3);

        // Occupied slot: another request scheduled with the same provider at 14-16, then this one
        // tries to move into 14-16.
        var order2 = S10Support.SeedDeliveredOrder(f.Host, f.Host.Identity.Users.Single(u => u.Email == "s10.inst.reschedule.customer@example.com").Id, f.Order.CustomerProfileId, Guid.NewGuid(), "Second appliance");
        var (c2, request2Id, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, order2, date);
        c2.StatusCode.Should().Be(HttpStatusCode.Created);
        var start2 = new DateTimeOffset(date.ToDateTime(new TimeOnly(14, 0)), TimeSpan.Zero);
        var end2 = new DateTimeOffset(date.ToDateTime(new TimeOnly(16, 0)), TimeSpan.Zero);
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, request2Id, f.Provider.ProviderId, start2, end2)).StatusCode
            .Should().Be(HttpStatusCode.OK);

        var occupied = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(date, 14, 16) }, reason = "Try occupied" }, f.CustomerCsrf);
        occupied.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(occupied)).Should().Be(ErrorCodes.AppointmentSlotUnavailable);
    }

    [Fact]
    public async Task Confirm_requires_provider_evidence_then_completes_idempotently_or_fails()
    {
        var f = await BuildAsync("s10.inst.confirm");
        var date = S10Support.WorkingDate(f.Host);
        var (created, requestId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Before start: confirm is an illegal transition (Scheduled has no evidence and is not started).
        var beforeStart = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/confirm", new { satisfied = true }, f.CustomerCsrf);
        beforeStart.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(beforeStart)).Should().Be(ErrorCodes.InstallationCompletionEvidenceRequired);

        // Provider start.
        var started = await S9Http.SendAsync(f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/start", null, f.Provider.Csrf);
        started.StatusCode.Should().Be(HttpStatusCode.OK);
        var startedJson = await S9Http.JsonAsync(started);
        startedJson.GetProperty("status").GetString().Should().Be("InProgress");
        startedJson.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("InProgress");

        // Confirm before provider evidence is recorded: 409 installation evidence required.
        var noEvidence = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/confirm", new { satisfied = true }, f.CustomerCsrf);
        noEvidence.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(noEvidence)).Should().Be(ErrorCodes.InstallationCompletionEvidenceRequired);

        // Provider complete rejects wrong-purpose and foreign files.
        var wrongFile = f.Host.SeedOwnedFile(f.Provider.UserId, "ProductImage");
        var wrongPurpose = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/complete",
            new { evidenceFileId = wrongFile.Id }, f.Provider.Csrf);
        wrongPurpose.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var customerFile = f.Host.SeedOwnedFile(f.Host.Identity.Users.Single(u => u.Email == "s10.inst.confirm.customer@example.com").Id, "InstallationEvidence");
        var foreignEvidence = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/complete",
            new { evidenceFileId = customerFile.Id }, f.Provider.Csrf);
        foreignEvidence.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var evidence = f.Host.SeedOwnedFile(f.Provider.UserId, "InstallationEvidence");
        var completed = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/complete",
            new { evidenceFileId = evidence.Id, notes = "Checked and tested", technicianName = "Tech One" }, f.Provider.Csrf);
        completed.StatusCode.Should().Be(HttpStatusCode.OK);
        var completedJson = await S9Http.JsonAsync(completed);
        completedJson.GetProperty("status").GetString().Should().Be("InProgress");
        completedJson.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("Completed");
        completedJson.GetProperty("evidence").GetArrayLength().Should().Be(1);
        completedJson.GetProperty("allowedActions").EnumerateArray().Select(item => item.GetString()).Should().NotContain("confirm");
        var awaiting = await S9Http.JsonAsync(await f.Customer.GetAsync($"/api/v1/installations/{requestId}"));
        awaiting.GetProperty("allowedActions").EnumerateArray().Select(item => item.GetString()).Should().Contain("confirm");

        // Customer confirm satisfied: 200 Completed; repeat is idempotent 200; a failed repeat is 409.
        var confirm = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/confirm",
            new { satisfied = true, rating = 5, comment = "Great work" }, f.CustomerCsrf);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmJson = await S9Http.JsonAsync(confirm);
        confirmJson.GetProperty("status").GetString().Should().Be("Completed");
        confirmJson.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("Completed");

        var replay = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/confirm",
            new { satisfied = true }, f.CustomerCsrf);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(replay)).GetProperty("status").GetString().Should().Be("Completed");

        var failedReplay = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/confirm",
            new { satisfied = false, comment = "Too late" }, f.CustomerCsrf);
        failedReplay.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(failedReplay)).Should().Be(ErrorCodes.Conflict);

        // Provider rating was recorded once (idempotent replay did not rate again).
        var providerRow = f.Host.Installations.Providers.Single(row => row.Id == f.Provider.ProviderId);
        providerRow.RatingCount.Should().Be(1);
        providerRow.RatingAverage.Should().Be(5m);

        // Rescheduling or confirming a completed request is refused.
        var rescheduleCompleted = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(date, 12, 14) }, reason = "Again" }, f.CustomerCsrf);
        rescheduleCompleted.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(rescheduleCompleted)).Should().Be(ErrorCodes.IllegalStateTransition);

        // Dissatisfied confirmation records Failed, notifies admins, and keeps history.
        var order2 = S10Support.SeedDeliveredOrder(f.Host, f.Host.Identity.Users.Single(u => u.Email == "s10.inst.confirm.customer@example.com").Id, f.Order.CustomerProfileId, Guid.NewGuid(), "Second appliance");
        var (c2, request2Id, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, order2, date);
        c2.StatusCode.Should().Be(HttpStatusCode.Created);
        var secondStart = new DateTimeOffset(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var secondEnd = new DateTimeOffset(date.ToDateTime(new TimeOnly(14, 0)), TimeSpan.Zero);
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, request2Id, f.Provider.ProviderId, secondStart, secondEnd))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.SendAsync(f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{request2Id}/start", null, f.Provider.Csrf)).StatusCode.Should().Be(HttpStatusCode.OK);
        var evidence2 = f.Host.SeedOwnedFile(f.Provider.UserId, "InstallationEvidence");
        (await S9Http.SendAsync(f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{request2Id}/complete",
            new { evidenceFileId = evidence2.Id }, f.Provider.Csrf)).StatusCode.Should().Be(HttpStatusCode.OK);

        var notSatisfied = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{request2Id}/confirm",
            new { satisfied = false, comment = "Leaking pipe", rating = 1 }, f.CustomerCsrf);
        notSatisfied.StatusCode.Should().Be(HttpStatusCode.OK);
        var failedJson = await S9Http.JsonAsync(notSatisfied);
        failedJson.GetProperty("status").GetString().Should().Be("Failed");
        failedJson.GetProperty("history").EnumerateArray()
            .Select(item => item.GetProperty("status").GetString())
            .Should().Contain("Failed");
        f.Host.Installations.Notifications.Should().Contain(notification =>
            notification.TitleEn == "Installation reported failed" && notification.BodyEn!.Contains("Leaking pipe"));
    }

    [Fact]
    public async Task Provider_fail_requires_in_progress_and_a_reason_and_notifies_customer_and_admins()
    {
        var f = await BuildAsync("s10.inst.fail");
        var date = S10Support.WorkingDate(f.Host);
        var (created, requestId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Scheduled (not started): fail is illegal.
        var early = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/fail",
            new { reason = "Not started" }, f.Provider.Csrf);
        early.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await S9Http.ErrorCodeAsync(early)).Should().Be(ErrorCodes.IllegalStateTransition);

        (await S9Http.SendAsync(f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/start", null, f.Provider.Csrf)).StatusCode
            .Should().Be(HttpStatusCode.OK);

        var blank = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/fail",
            new { reason = "" }, f.Provider.Csrf);
        blank.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(blank)).Should().Be(ErrorCodes.ValidationError);

        var failed = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/fail",
            new { reason = "Unsafe wiring" }, f.Provider.Csrf);
        failed.StatusCode.Should().Be(HttpStatusCode.OK);
        var failedJson = await S9Http.JsonAsync(failed);
        failedJson.GetProperty("status").GetString().Should().Be("Failed");
        failedJson.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("Failed");
        failedJson.GetProperty("history").EnumerateArray()
            .Select(item => item.GetProperty("status").GetString())
            .Should().Contain("Failed");
        f.Host.Installations.Notifications.Should().Contain(notification => notification.UserId == f.CustomerId && notification.TitleEn == "Installation failed");
        f.Host.Installations.Notifications.Should().Contain(notification => notification.TitleEn == "Installation failed" && notification.UserId != f.CustomerId);
    }

    [Fact]
    public async Task Provider_routes_404_for_foreign_providers_and_unlinked_accounts_see_an_empty_list()
    {
        var f = await BuildAsync("s10.inst.scope");
        var date = S10Support.WorkingDate(f.Host);
        var (created, requestId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.SendAsync(f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/start", null, f.Provider.Csrf)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Another provider sees an empty list and 404 on every provider mutation and on detail.
        var other = await S10Support.ProviderAsync(f.Host, "s10.inst.scope.other@example.com", "Other Co");
        var otherList = await S9Http.JsonAsync(await other.Client.GetAsync("/api/v1/provider/installations"));
        otherList.GetProperty("totalCount").GetInt32().Should().Be(0);
        (await other.Client.GetAsync($"/api/v1/installations/{requestId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        foreach (var (url, body) in new (string, object?)[]
        {
            ($"/api/v1/provider/installations/{requestId}/start", null),
            ($"/api/v1/provider/installations/{requestId}/complete", new { evidenceFileId = Guid.NewGuid() }),
            ($"/api/v1/provider/installations/{requestId}/fail", new { reason = "Foreign" }),
        })
        {
            (await S9Http.SendAsync(other.Client, HttpMethod.Post, url, body, other.Csrf)).StatusCode
                .Should().Be(HttpStatusCode.NotFound, $"foreign provider {url}");
        }

        // A provider-role account with no provider row: list 200 empty, mutations 404.
        var (unlinked, unlinkedCsrf) = await CompanyTestSupport.SignInAsync(f.Host, "s10.inst.scope.unlinked@example.com", SouqSmart.Domain.Security.RoleCodes.ServiceProvider);
        var unlinkedList = await unlinked.GetAsync("/api/v1/provider/installations");
        unlinkedList.StatusCode.Should().Be(HttpStatusCode.OK);
        (await S9Http.JsonAsync(unlinkedList)).GetProperty("totalCount").GetInt32().Should().Be(0);
        (await S9Http.SendAsync(unlinked, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/start", null, unlinkedCsrf)).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Body_ids_are_checked_for_items_provider_and_files()
    {
        var f = await BuildAsync("s10.inst.bodyids");
        var date = S10Support.WorkingDate(f.Host);

        // Item ids: duplicate or empty ids are validation errors; unknown ids are not found.
        var duplicateItems = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date, [f.Order.ItemAId, f.Order.ItemAId]), f.CustomerCsrf);
        duplicateItems.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(duplicateItems)).Should().Be(ErrorCodes.ValidationError);

        var emptyItems = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date, []), f.CustomerCsrf);
        emptyItems.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(emptyItems)).Should().Be(ErrorCodes.ValidationError);

        var unknownItem = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(f.Order, date, [f.Order.ItemAId, Guid.NewGuid()]), f.CustomerCsrf);
        unknownItem.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var (created, requestId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        // Provider id: empty is a validation error; an unknown provider is not found.
        var emptyProvider = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, Guid.Empty);
        emptyProvider.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(emptyProvider)).Should().Be(ErrorCodes.ValidationError);

        var unknownProvider = await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, Guid.NewGuid());
        unknownProvider.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // File ids: unknown evidence, foreign signature and foreign photo are all refused.
        (await S10Support.AssignAsync(f.Admin, f.AdminCsrf, requestId, f.Provider.ProviderId)).StatusCode
            .Should().Be(HttpStatusCode.OK);
        (await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/start",
            null, f.Provider.Csrf)).StatusCode.Should().Be(HttpStatusCode.OK);

        var unknownEvidence = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/complete",
            new { evidenceFileId = Guid.NewGuid() }, f.Provider.Csrf);
        unknownEvidence.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var (otherClient, _, otherUserId, _) = await S10Support.CustomerAsync(
            f.Host, "s10.inst.bodyids.other@example.com");
        var foreignFile = f.Host.SeedOwnedFile(otherUserId, "InstallationEvidence");
        var foreignEvidence = await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/complete",
            new { evidenceFileId = foreignFile.Id }, f.Provider.Csrf);
        foreignEvidence.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var ownEvidence = f.Host.SeedOwnedFile(f.Provider.UserId, "InstallationEvidence");
        (await S9Http.SendAsync(
            f.Provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{requestId}/complete",
            new { evidenceFileId = ownEvidence.Id }, f.Provider.Csrf)).StatusCode.Should().Be(HttpStatusCode.OK);

        var foreignSignature = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/confirm",
            new { satisfied = true, signatureFileAssetId = foreignFile.Id }, f.CustomerCsrf);
        foreignSignature.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var foreignPhoto = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, $"/api/v1/installations/{requestId}/confirm",
            new { satisfied = true, photos = new[] { foreignFile.Id } }, f.CustomerCsrf);
        foreignPhoto.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // None of the refused file ids wrote a transition.
        var row = f.Host.Installations.Requests.Single(candidate => candidate.Id == requestId);
        row.Status.Should().Be(InstallationRequestStatus.InProgress);
        row.SignatureFileAssetId.Should().BeNull();

        // An unknown consultation attachment is not found either.
        var consultation = await S9Http.SendAsync(
            f.Customer, HttpMethod.Post, "/api/v1/consultations",
            new
            {
                topic = "Design",
                description = "Attachment check",
                preferredChannel = "Phone",
                contact = new { name = "Test", phone = "+201000000000" },
                attachmentFileAssetIds = new[] { Guid.NewGuid() },
            }, f.CustomerCsrf);
        consultation.StatusCode.Should().Be(HttpStatusCode.NotFound);
        _ = otherClient;
    }

    [Fact]
    public async Task Lists_filter_sort_and_validate_paging_and_filters()
    {
        var f = await BuildAsync("s10.inst.lists");
        var date = S10Support.WorkingDate(f.Host);
        var (first, firstId, _) = await S10Support.CreateInstallationAsync(f.Host, f.Customer, f.CustomerCsrf, f.Order, date);
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        f.Host.Clock.Advance(TimeSpan.FromMinutes(5));
        var (second, secondId, _) = await S10Support.CreateInstallationAsync(
            f.Host, f.Customer, f.CustomerCsrf, S10Support.SeedDeliveredOrder(f.Host, f.Host.Identity.Users.Single(u => u.Email == "s10.inst.lists.customer@example.com").Id, f.Order.CustomerProfileId, Guid.NewGuid(), "Second"), date);
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var defaultPage = await S9Http.JsonAsync(await f.Customer.GetAsync("/api/v1/installations"));
        defaultPage.GetProperty("totalCount").GetInt32().Should().Be(2);
        defaultPage.GetProperty("data")[0].GetProperty("id").GetGuid().Should().Be(secondId, "default sort is newest requestedAt first");
        defaultPage.GetProperty("data")[1].GetProperty("id").GetGuid().Should().Be(firstId);

        var ascending = await S9Http.JsonAsync(await f.Customer.GetAsync("/api/v1/installations?sort=requestedAt"));
        ascending.GetProperty("data")[0].GetProperty("id").GetGuid().Should().Be(firstId);

        var paged = await S9Http.JsonAsync(await f.Customer.GetAsync("/api/v1/installations?pageIndex=2&pageSize=1"));
        paged.GetProperty("data").GetArrayLength().Should().Be(1);
        paged.GetProperty("data")[0].GetProperty("id").GetGuid().Should().Be(firstId);
        paged.GetProperty("totalCount").GetInt32().Should().Be(2);

        var filtered = await S9Http.JsonAsync(await f.Customer.GetAsync("/api/v1/installations?status=Requested"));
        filtered.GetProperty("totalCount").GetInt32().Should().Be(2);
        var emptyFilter = await S9Http.JsonAsync(await f.Customer.GetAsync("/api/v1/installations?status=Completed"));
        emptyFilter.GetProperty("totalCount").GetInt32().Should().Be(0);

        var badStatus = await f.Customer.GetAsync("/api/v1/installations?status=NotAStatus");
        badStatus.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(badStatus)).Should().Be(ErrorCodes.InvalidFilter);

        var badSort = await f.Customer.GetAsync("/api/v1/installations?sort=nope");
        badSort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(badSort)).Should().Be(ErrorCodes.InvalidSort);

        var badRange = await f.Customer.GetAsync($"/api/v1/installations?createdFrom={date:yyyy-MM-dd}T10:00:00Z&createdTo={date:yyyy-MM-dd}T09:00:00Z");
        badRange.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S9Http.ErrorCodeAsync(badRange)).Should().Be(ErrorCodes.InvalidFilter);

        var tooLarge = await f.Customer.GetAsync("/api/v1/installations?pageSize=101");
        tooLarge.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Admin list validation uses the same rules.
        (await f.Admin.GetAsync("/api/v1/admin/installations?sort=nope")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // Provider list validation for an unassigned provider (no provider row) still validates filters.
        (await f.Provider.Client.GetAsync("/api/v1/provider/installations?status=NotAStatus")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
