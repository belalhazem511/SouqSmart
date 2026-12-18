using System.Net;
using System.Text.Json;
using FluentAssertions;
using SouqSmart.Domain.Enums;
using SouqSmart.Tests.S9;

namespace SouqSmart.Tests.S10;

/// <summary>
/// Every S10 write returns exactly the row that the store now holds: installation create, reschedule,
/// confirm, admin assign, provider start/complete/fail and consultation create. No field is taken
/// from the request body instead of the stored row.
/// </summary>
public sealed class S10ResponseEqualityTests
{
    [Fact]
    public async Task Every_s10_write_response_matches_the_stored_rows()
    {
        using var host = new S10TestHost();
        var (customer, csrf, customerId, profileId) =
            await S10Support.CustomerAsync(host, "s10.eq.customer@example.com");
        var (admin, adminCsrf, _) = await S10Support.AdminAsync(host, "s10.eq.admin@example.com");
        var provider = await S10Support.ProviderAsync(host, "s10.eq.provider@example.com", "Equality Provider");
        var order = S10Support.SeedDeliveredOrder(host, customerId, profileId, Guid.NewGuid());
        var date = S10Support.WorkingDate(host);

        // 1. POST /installations
        var create = await S9Http.SendAsync(
            customer, HttpMethod.Post, "/api/v1/installations",
            S10Support.CreateInstallationBody(order, date), csrf);
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await S9Http.JsonAsync(create);
        var row = host.Installations.Requests.Single();
        row.Id.Should().Be(created.GetProperty("id").GetGuid());
        row.RequestNumber.Should().Be(created.GetProperty("reference").GetString());
        row.Status.ToString().Should().Be(created.GetProperty("status").GetString());
        row.CustomerUserId.Should().Be(customerId);
        row.OrderId.Should().Be(order.OrderId);
        row.Notes.Should().Be("Ring the bell");
        row.AccessNotes.Should().Be("Gate code 12");
        row.ContactName.Should().Be(created.GetProperty("contact").GetProperty("name").GetString());
        row.ContactPhone.Should().Be(created.GetProperty("contact").GetProperty("phone").GetString());
        created.GetProperty("order").GetProperty("id").GetGuid().Should().Be(row.OrderId!.Value);
        created.GetProperty("items").GetArrayLength().Should().Be(1);
        created.GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(order.ItemAId);
        row.AddressSnapshot.Should().Contain("\"city\":\"Cairo\"");

        // 2. POST /admin/installations/{id}/assign
        var assign = await S10Support.AssignAsync(admin, adminCsrf, row.Id, provider.ProviderId);
        assign.StatusCode.Should().Be(HttpStatusCode.OK);
        var assigned = await S9Http.JsonAsync(assign);
        row = host.Installations.Requests.Single(candidate => candidate.Id == row.Id);
        row.Status.Should().Be(InstallationRequestStatus.Scheduled);
        row.ServiceProviderId.Should().Be(provider.ProviderId);
        var appointment = host.Installations.Appointments.Single(candidate => candidate.InstallationRequestId == row.Id);
        appointment.Status.Should().Be(InstallationAppointmentStatus.Scheduled);
        assigned.GetProperty("status").GetString().Should().Be(row.Status.ToString());
        assigned.GetProperty("appointments").GetArrayLength().Should().Be(1);
        var assignedAppointment = assigned.GetProperty("appointments")[0];
        assignedAppointment.GetProperty("id").GetGuid().Should().Be(appointment.Id);
        assignedAppointment.GetProperty("status").GetString().Should().Be(appointment.Status.ToString());
        assignedAppointment.GetProperty("scheduledAt").GetDateTimeOffset().Should().Be(appointment.ScheduledStart);
        assignedAppointment.GetProperty("windowEnd").GetDateTimeOffset().Should().Be(appointment.ScheduledEnd);
        assignedAppointment.GetProperty("provider").GetProperty("id").GetGuid().Should().Be(provider.ProviderId);

        // 3. POST /installations/{id}/reschedule
        var reschedule = await S9Http.SendAsync(
            customer, HttpMethod.Post, $"/api/v1/installations/{row.Id}/reschedule",
            new { preferredWindows = new[] { S10Support.Window(date, 12, 14) }, reason = "Move to noon" }, csrf);
        reschedule.StatusCode.Should().Be(HttpStatusCode.OK);
        var rescheduled = await S9Http.JsonAsync(reschedule);
        row = host.Installations.Requests.Single(candidate => candidate.Id == row.Id);
        row.Status.Should().Be(InstallationRequestStatus.Assigned);
        row.ScheduledAt.Should().BeNull();
        var appointments = host.Installations.Appointments
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderBy(candidate => candidate.CreatedAt)
            .ThenBy(candidate => candidate.Id)
            .ToList();
        appointments.Should().HaveCount(2);
        appointments[0].Status.Should().Be(InstallationAppointmentStatus.Rescheduled);
        appointments[1].Status.Should().Be(InstallationAppointmentStatus.Requested);
        appointments[1].Reason.Should().Be("Move to noon");
        rescheduled.GetProperty("status").GetString().Should().Be(row.Status.ToString());
        rescheduled.GetProperty("appointments").GetArrayLength().Should().Be(2);
        rescheduled.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("Rescheduled");
        var latest = rescheduled.GetProperty("appointments")[1];
        latest.GetProperty("id").GetGuid().Should().Be(appointments[1].Id);
        latest.GetProperty("status").GetString().Should().Be(appointments[1].Status.ToString());
        latest.GetProperty("scheduledAt").GetDateTimeOffset().Should().Be(appointments[1].ScheduledStart);

        // 4. Second assign -> Scheduled on the Requested appointment.
        var reassign = await S10Support.AssignAsync(admin, adminCsrf, row.Id, provider.ProviderId);
        reassign.StatusCode.Should().Be(HttpStatusCode.OK);
        var reassigned = await S9Http.JsonAsync(reassign);
        row = host.Installations.Requests.Single(candidate => candidate.Id == row.Id);
        row.Status.Should().Be(InstallationRequestStatus.Scheduled);
        appointments = host.Installations.Appointments
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderBy(candidate => candidate.CreatedAt)
            .ThenBy(candidate => candidate.Id)
            .ToList();
        appointments[1].Status.Should().Be(InstallationAppointmentStatus.Scheduled);
        row.ScheduledAt.Should().Be(appointments[1].ScheduledStart);
        reassigned.GetProperty("status").GetString().Should().Be(row.Status.ToString());
        reassigned.GetProperty("appointments").GetArrayLength().Should().Be(2);
        reassigned.GetProperty("appointments")[1].GetProperty("status").GetString().Should().Be("Scheduled");

        // 5. POST /provider/installations/{id}/start
        var start = await S9Http.SendAsync(
            provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{row.Id}/start", null, provider.Csrf);
        start.StatusCode.Should().Be(HttpStatusCode.OK);
        var started = await S9Http.JsonAsync(start);
        row = host.Installations.Requests.Single(candidate => candidate.Id == row.Id);
        row.Status.Should().Be(InstallationRequestStatus.InProgress);
        appointments = host.Installations.Appointments
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderBy(candidate => candidate.CreatedAt)
            .ThenBy(candidate => candidate.Id)
            .ToList();
        appointments[1].Status.Should().Be(InstallationAppointmentStatus.InProgress);
        started.GetProperty("status").GetString().Should().Be(row.Status.ToString());
        started.GetProperty("appointments")[1].GetProperty("status").GetString().Should().Be("InProgress");

        // 6. POST /provider/installations/{id}/complete
        var evidence = host.SeedOwnedFile(provider.UserId, "InstallationEvidence");
        var complete = await S9Http.SendAsync(
            provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{row.Id}/complete",
            new { evidenceFileId = evidence.Id, notes = "Installed and tested", technicianName = "Tech One" },
            provider.Csrf);
        complete.StatusCode.Should().Be(HttpStatusCode.OK);
        var completed = await S9Http.JsonAsync(complete);
        row = host.Installations.Requests.Single(candidate => candidate.Id == row.Id);
        row.Status.Should().Be(InstallationRequestStatus.InProgress);
        appointments = host.Installations.Appointments
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderBy(candidate => candidate.CreatedAt)
            .ThenBy(candidate => candidate.Id)
            .ToList();
        appointments[1].Status.Should().Be(InstallationAppointmentStatus.Completed);
        appointments[1].EvidenceFileId.Should().Be(evidence.Id);
        appointments[1].CompletionNotes.Should().Be("Installed and tested");
        appointments[1].TechnicianName.Should().Be("Tech One");
        completed.GetProperty("status").GetString().Should().Be(row.Status.ToString());
        completed.GetProperty("appointments")[1].GetProperty("status").GetString().Should().Be("Completed");
        completed.GetProperty("appointments")[1].GetProperty("notes").GetString().Should().Be("Installed and tested");
        completed.GetProperty("evidence").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .Should().Contain(evidence.Id);

        // 7. POST /installations/{id}/confirm
        var confirm = await S9Http.SendAsync(
            customer, HttpMethod.Post, $"/api/v1/installations/{row.Id}/confirm",
            new { satisfied = true, rating = 5, comment = "Excellent work" }, csrf);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmed = await S9Http.JsonAsync(confirm);
        row = host.Installations.Requests.Single(candidate => candidate.Id == row.Id);
        row.Status.Should().Be(InstallationRequestStatus.Completed);
        row.Rating.Should().Be(5);
        row.CustomerComment.Should().Be("Excellent work");
        appointments = host.Installations.Appointments
            .Where(candidate => candidate.InstallationRequestId == row.Id)
            .OrderBy(candidate => candidate.CreatedAt)
            .ThenBy(candidate => candidate.Id)
            .ToList();
        appointments[0].Status.Should().Be(InstallationAppointmentStatus.Rescheduled);
        appointments[1].Status.Should().Be(InstallationAppointmentStatus.Completed);
        var providerRow = host.Installations.Providers.Single(candidate => candidate.Id == provider.ProviderId);
        providerRow.RatingCount.Should().Be(1);
        providerRow.RatingAverage.Should().Be(5m);
        confirmed.GetProperty("status").GetString().Should().Be(row.Status.ToString());
        confirmed.GetProperty("history").EnumerateArray()
            .Select(item => item.GetProperty("status").GetString())
            .Should().Contain("Completed");

        // 8. POST /provider/installations/{id}/fail (second request)
        var order2 = S10Support.SeedDeliveredOrder(
            host, customerId, profileId, Guid.NewGuid(), "Second appliance");
        var (secondCreate, secondId, _) = await S10Support.CreateInstallationAsync(host, customer, csrf, order2, date);
        secondCreate.StatusCode.Should().Be(HttpStatusCode.Created);
        var secondRow = host.Installations.Requests.Single(candidate => candidate.Id == secondId);
        (await S10Support.AssignAsync(admin, adminCsrf, secondId, provider.ProviderId)).StatusCode
            .Should().Be(HttpStatusCode.OK);
        (await S9Http.SendAsync(
            provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{secondId}/start", null, provider.Csrf))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var fail = await S9Http.SendAsync(
            provider.Client, HttpMethod.Post, $"/api/v1/provider/installations/{secondId}/fail",
            new { reason = "Unsafe wiring" }, provider.Csrf);
        fail.StatusCode.Should().Be(HttpStatusCode.OK);
        var failed = await S9Http.JsonAsync(fail);
        secondRow = host.Installations.Requests.Single(candidate => candidate.Id == secondRow.Id);
        secondRow.Status.Should().Be(InstallationRequestStatus.Failed);
        secondRow.FailureReason.Should().Be("Unsafe wiring");
        var failedAppointment = host.Installations.Appointments
            .Where(candidate => candidate.InstallationRequestId == secondRow.Id)
            .OrderBy(candidate => candidate.CreatedAt)
            .ThenBy(candidate => candidate.Id)
            .Last();
        failedAppointment.Status.Should().Be(InstallationAppointmentStatus.Failed);
        failedAppointment.Reason.Should().Be("Unsafe wiring");
        failed.GetProperty("status").GetString().Should().Be(secondRow.Status.ToString());
        failed.GetProperty("appointments")[0].GetProperty("status").GetString().Should().Be("Failed");
        failed.GetProperty("history").EnumerateArray()
            .Select(item => item.GetProperty("status").GetString())
            .Should().Contain("Failed");

        // 9. POST /consultations
        var attachment = host.SeedOwnedFile(customerId, "ConsultationAttachment");
        var slotDate = DateOnly.FromDateTime(host.Clock.UtcNow.AddDays(2).UtcDateTime);
        var consultation = await S9Http.SendAsync(
            customer, HttpMethod.Post, "/api/v1/consultations",
            new
            {
                topic = "Design",
                description = "Please advise on the living room design.",
                preferredChannel = "Phone",
                preferredSlots = new[] { S10Support.Window(slotDate, 10, 11) },
                contact = new { name = "Test Customer", phone = "+201234567890" },
                attachmentFileAssetIds = new[] { attachment.Id },
            },
            csrf);
        consultation.StatusCode.Should().Be(HttpStatusCode.Created);
        var consultationJson = await S9Http.JsonAsync(consultation);
        var consultationRow = host.Consultations.Requests.Single();
        consultationRow.Id.Should().Be(consultationJson.GetProperty("id").GetGuid());
        consultationRow.RequestNumber.Should().Be(consultationJson.GetProperty("reference").GetString());
        consultationRow.Topic.ToString().Should().Be(consultationJson.GetProperty("topic").GetString());
        consultationRow.Status.ToString().Should().Be(consultationJson.GetProperty("status").GetString());
        consultationRow.Channel.ToString().Should().Be(consultationJson.GetProperty("channel").GetString());
        consultationRow.Description.Should().Be(consultationJson.GetProperty("description").GetString());
        consultationRow.CustomerUserId.Should().Be(customerId);
        consultationRow.ContactName.Should().Be(consultationJson.GetProperty("contact").GetProperty("name").GetString());
        consultationRow.ContactPhone.Should().Be(consultationJson.GetProperty("contact").GetProperty("phone").GetString());
        consultationRow.PreferredSlots.Should().Contain(slotDate.ToString("yyyy-MM-dd")).And.Contain("10:00").And.Contain("11:00");
        consultationRow.AttachmentFileIds.Should().Contain(attachment.Id.ToString());
        consultationJson.GetProperty("preferredSlots").GetArrayLength().Should().Be(1);
        consultationJson.GetProperty("preferredSlots")[0].GetProperty("date").GetString()
            .Should().Be(slotDate.ToString("yyyy-MM-dd"));
        consultationJson.GetProperty("attachments")[0].GetProperty("id").GetGuid().Should().Be(attachment.Id);
        consultationJson.GetProperty("canCancel").GetBoolean().Should().BeTrue();
        consultationJson.GetProperty("history").GetArrayLength().Should().BeGreaterThan(0);
    }
}
