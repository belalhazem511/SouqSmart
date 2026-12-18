using System.Globalization;
using System.Text.Json;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Installations;

public sealed record InstallationContactInput(string? Name, string? Phone);

public sealed record InstallationInlineAddressInput(
    string? Label,
    string? RecipientName,
    string? Phone,
    string? Governorate,
    string? City,
    string? District,
    string? StreetLine1,
    string? StreetLine2,
    string? BuildingNumber,
    string? Floor,
    string? Apartment,
    string? PostalCode);

public sealed record InstallationContactDto(string Name, string Phone);

public sealed record InstallationOrderDto(Guid Id, string OrderNumber);

public sealed record InstallationItemDto(
    Guid Id,
    string ProductNameAr,
    string ProductNameEn,
    string VariantNameAr,
    string VariantNameEn,
    int Quantity);

public sealed record InstallationSummaryAppointmentDto(
    Guid Id,
    DateTimeOffset ScheduledAt,
    DateTimeOffset WindowEnd,
    string Status);

public sealed record InstallationSummaryDto(
    Guid Id,
    string Reference,
    string Status,
    string ProductSummary,
    string City,
    DateTimeOffset RequestedAt,
    InstallationSummaryAppointmentDto? Appointment,
    bool CanReschedule,
    bool CanConfirm);

public sealed record InstallationProviderDto(Guid Id, string NameAr, string NameEn, string? Phone);

public sealed record InstallationAppointmentDto(
    Guid Id,
    DateTimeOffset ScheduledAt,
    DateTimeOffset WindowEnd,
    string Status,
    InstallationProviderDto? Provider,
    string? Notes);

public sealed record InstallationDetailDto(
    Guid Id,
    string Reference,
    string Status,
    InstallationOrderDto Order,
    IReadOnlyList<InstallationItemDto> Items,
    JsonElement Address,
    InstallationContactDto Contact,
    IReadOnlyList<InstallationAppointmentDto> Appointments,
    IReadOnlyList<DocumentRefDto> Evidence,
    IReadOnlyList<StatusEventDto> History,
    IReadOnlyList<string> AllowedActions);

public sealed record InstallationCreateResult(InstallationDetailDto Detail, bool Created);

internal static class InstallationJson
{
    private sealed record StoredWindow(string Date, string From, string To);
    private static readonly JsonSerializerOptions AddressJson = new(JsonSerializerDefaults.Web);

    private sealed record StoredAddress(
        string Label,
        string RecipientName,
        string Phone,
        string Governorate,
        string City,
        string? District,
        string StreetLine1,
        string? StreetLine2,
        string? BuildingNumber,
        string? Floor,
        string? Apartment,
        string? PostalCode);

    public static string SerializeWindows(IReadOnlyList<PreferredWindowInput> windows) =>
        JsonSerializer.Serialize(windows.Select(window => new StoredWindow(
            window.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            window.From.ToString("HH:mm", CultureInfo.InvariantCulture),
            window.To.ToString("HH:mm", CultureInfo.InvariantCulture))));

    public static IReadOnlyList<PreferredWindowInput> ParseWindows(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            var stored = JsonSerializer.Deserialize<List<StoredWindow>>(json) ?? [];
            return stored.Select(item => new PreferredWindowInput(
                DateOnly.ParseExact(item.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                TimeOnly.ParseExact(item.From, "HH:mm", CultureInfo.InvariantCulture),
                TimeOnly.ParseExact(item.To, "HH:mm", CultureInfo.InvariantCulture))).ToArray();
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            return [];
        }
    }

    public static IReadOnlyList<Guid> ParseGuids(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return (JsonSerializer.Deserialize<List<Guid>>(json) ?? []).ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string SerializeGuids(IEnumerable<Guid> ids) =>
        JsonSerializer.Serialize(ids.Distinct().ToArray());

    public static string AddressFrom(Address address) =>
        JsonSerializer.Serialize(new StoredAddress(
            address.Label,
            address.RecipientName,
            address.Phone,
            address.Governorate,
            address.City,
            address.District,
            address.StreetLine1,
            address.StreetLine2,
            address.BuildingNumber,
            address.Floor,
            address.Apartment,
            address.PostalCode), AddressJson);

    public static string AddressFrom(InstallationInlineAddressInput address)
    {
        if (string.IsNullOrWhiteSpace(address.Governorate)
            || string.IsNullOrWhiteSpace(address.City)
            || string.IsNullOrWhiteSpace(address.StreetLine1)
            || string.IsNullOrWhiteSpace(address.RecipientName)
            || string.IsNullOrWhiteSpace(address.Phone))
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        return JsonSerializer.Serialize(new StoredAddress(
            string.IsNullOrWhiteSpace(address.Label) ? "Installation" : address.Label.Trim(),
            address.RecipientName.Trim(),
            address.Phone.Trim(),
            address.Governorate.Trim(),
            address.City.Trim(),
            Trim(address.District),
            address.StreetLine1.Trim(),
            Trim(address.StreetLine2),
            Trim(address.BuildingNumber),
            Trim(address.Floor),
            Trim(address.Apartment),
            Trim(address.PostalCode)), AddressJson);
    }

    public static JsonElement ParseAddress(string snapshot)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(snapshot) ? "{}" : snapshot);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var fallback = JsonDocument.Parse("{}");
            return fallback.RootElement.Clone();
        }
    }

    public static (string Governorate, string City) AddressLocation(string snapshot)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(snapshot) ? "{}" : snapshot);
            var root = document.RootElement;
            var governorate = ReadString(root, "governorate");
            var city = ReadString(root, "city");
            return (governorate, city);
        }
        catch (JsonException)
        {
            return (string.Empty, string.Empty);
        }
    }

    public static string OpenItemSetKey(IEnumerable<Guid> itemIds) =>
        string.Join(",", itemIds.Distinct().OrderBy(id => id));

    private static string ReadString(JsonElement root, string name)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString() ?? string.Empty;
            }
        }

        return string.Empty;
    }

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal static class InstallationRules
{
    public static void ValidateWindows(IReadOnlyList<PreferredWindowInput>? windows, IInstallationSettings settings)
    {
        if (windows is null || windows.Count is < 1 or > 3)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        foreach (var window in windows)
        {
            if (window.From >= window.To)
            {
                throw new BusinessRuleException(ErrorCodes.ValidationError);
            }

            var dayStart = new DateTimeOffset(window.Date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            var start = window.StartUtc;
            var end = window.EndUtc;
            if (start < dayStart.AddHours(settings.WorkingHoursStartUtc)
                || end > dayStart.AddHours(settings.WorkingHoursEndUtc))
            {
                throw new BusinessRuleException(ErrorCodes.AppointmentSlotUnavailable);
            }
        }
    }

    public static async Task EnsureSlotAvailableAsync(
        IInstallationStore store,
        IInstallationSettings settings,
        Guid providerId,
        PreferredWindowInput window,
        Guid? excludeAppointmentId,
        CancellationToken cancellationToken)
    {
        var overlapping = await store.CountOverlappingAppointmentsAsync(
            providerId,
            window.StartUtc,
            window.EndUtc,
            excludeAppointmentId,
            cancellationToken);
        if (overlapping >= settings.SlotCapacityPerWindow)
        {
            throw new BusinessRuleException(ErrorCodes.AppointmentSlotUnavailable);
        }
    }

    public static string StatusData(InstallationRequestStatus status, string? note = null) =>
        JsonSerializer.Serialize(new { status = status.ToString(), note });
}

internal static class InstallationDetailBuilder
{
    public static async Task<InstallationDetailDto> BuildAsync(
        IInstallationStore store,
        IFileAssetStore files,
        InstallationRequest request,
        bool viewerIsCustomer,
        bool viewerIsAdmin,
        Guid? viewerProviderId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var items = await LoadItemsAsync(store, request, cancellationToken);
        var order = request.OrderId is { } orderId ? await store.FindOrderAsync(orderId, cancellationToken) : null;
        var appointments = await store.ListAppointmentsAsync(request.Id, cancellationToken);
        var latestAppointment = appointments.LastOrDefault();
        var providerIds = appointments.Select(appointment => appointment.ServiceProviderId).Distinct().ToArray();
        var providers = providerIds.Length == 0
            ? new Dictionary<Guid, ServiceProvider>()
            : (await store.ListProvidersByIdsAsync(providerIds, cancellationToken)).ToDictionary(provider => provider.Id);

        var appointmentDtos = appointments.Select(appointment =>
        {
            providers.TryGetValue(appointment.ServiceProviderId, out var provider);
            var revealPhone = appointment.Status is InstallationAppointmentStatus.Scheduled
                or InstallationAppointmentStatus.InProgress
                or InstallationAppointmentStatus.Completed
                or InstallationAppointmentStatus.Failed;
            var providerDto = provider is null
                ? null
                : new InstallationProviderDto(
                    provider.Id,
                    provider.NameAr,
                    provider.NameEn,
                    revealPhone && (viewerIsCustomer || viewerIsAdmin || viewerProviderId == provider.Id)
                        ? provider.ContactPhone
                        : null);
            return new InstallationAppointmentDto(
                appointment.Id,
                appointment.ScheduledStart,
                appointment.ScheduledEnd,
                appointment.Status.ToString(),
                providerDto,
                appointment.CompletionNotes ?? appointment.Reason);
        }).ToArray();

        var evidenceIds = new List<Guid>();
        foreach (var appointment in appointments)
        {
            if (appointment.EvidenceFileId is { } evidenceId) evidenceIds.Add(evidenceId);
        }

        if (request.SignatureFileAssetId is { } signatureId) evidenceIds.Add(signatureId);
        evidenceIds.AddRange(InstallationJson.ParseGuids(request.CustomerPhotoFileIds));

        var evidence = new List<DocumentRefDto>();
        foreach (var id in evidenceIds.Distinct())
        {
            var asset = await files.FindAsync(id, cancellationToken);
            if (asset is not null)
            {
                evidence.Add(new DocumentRefDto(
                    asset.Id,
                    asset.Purpose,
                    asset.FileName,
                    asset.MimeType,
                    asset.ScanStatus.ToString(),
                    asset.CreatedAt));
            }
        }

        var audits = await store.ListAuditAsync(nameof(InstallationRequest), request.Id, 50, cancellationToken);
        var history = audits
            .OrderBy(audit => audit.CreatedAt)
            .ThenBy(audit => audit.Id)
            .Select(ToStatusEvent)
            .ToArray();

        var canReschedule = request.Status is not (InstallationRequestStatus.Completed
                or InstallationRequestStatus.Cancelled
                or InstallationRequestStatus.Requested)
            && latestAppointment is not null
            && latestAppointment.Status is not (InstallationAppointmentStatus.Cancelled
                or InstallationAppointmentStatus.Rescheduled
                or InstallationAppointmentStatus.Completed);
        var allowedActions = new List<string>();
        if (viewerIsCustomer || viewerIsAdmin)
        {
            if (canReschedule)
            {
                allowedActions.Add("reschedule");
            }

            if (request.Status is InstallationRequestStatus.InProgress or InstallationRequestStatus.Scheduled
                && latestAppointment?.EvidenceFileId is not null)
            {
                allowedActions.Add("confirm");
            }
        }

        if (viewerIsAdmin && request.Status is InstallationRequestStatus.Requested or InstallationRequestStatus.Assigned)
        {
            allowedActions.Add("assign");
        }

        if (viewerProviderId is { } providerViewerId && request.ServiceProviderId == providerViewerId)
        {
            if (request.Status == InstallationRequestStatus.Scheduled
                && latestAppointment?.Status == InstallationAppointmentStatus.Scheduled)
            {
                allowedActions.Add("start");
            }

            if (request.Status == InstallationRequestStatus.InProgress
                && latestAppointment?.Status == InstallationAppointmentStatus.InProgress)
            {
                allowedActions.Add("complete");
                allowedActions.Add("fail");
            }

            if (canReschedule)
            {
                allowedActions.Add("reschedule");
            }
        }

        return new InstallationDetailDto(
            request.Id,
            request.RequestNumber,
            request.Status.ToString(),
            new InstallationOrderDto(order?.Id ?? request.OrderId ?? Guid.Empty, order?.OrderNumber ?? string.Empty),
            items,
            InstallationJson.ParseAddress(request.AddressSnapshot),
            new InstallationContactDto(request.ContactName, request.ContactPhone),
            appointmentDtos,
            evidence,
            history,
            allowedActions);
    }

    public static async Task<IReadOnlyList<InstallationItemDto>> LoadItemsAsync(
        IInstallationStore store,
        InstallationRequest request,
        CancellationToken cancellationToken)
    {
        var ids = InstallationJson.ParseGuids(request.OrderItemIds);
        if (ids.Count == 0) return [];
        var items = await store.ListOrderItemsAsync(ids, cancellationToken);
        return items
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Select(item => new InstallationItemDto(
                item.Id,
                item.ProductNameAr,
                item.ProductNameEn,
                item.VariantNameAr,
                item.VariantNameEn,
                item.Quantity))
            .ToArray();
    }

    public static async Task<InstallationSummaryDto> BuildSummaryAsync(
        IInstallationStore store,
        InstallationRequest request,
        CancellationToken cancellationToken)
    {
        var latest = await store.FindLatestAppointmentAsync(request.Id, cancellationToken);
        var appointment = latest is null
            ? null
            : new InstallationSummaryAppointmentDto(
                latest.Id,
                latest.ScheduledStart,
                latest.ScheduledEnd,
                latest.Status.ToString());
        var canReschedule = request.Status is not (InstallationRequestStatus.Completed
                or InstallationRequestStatus.Cancelled
                or InstallationRequestStatus.Requested)
            && latest is not null
            && latest.Status is not (InstallationAppointmentStatus.Cancelled
                or InstallationAppointmentStatus.Rescheduled
                or InstallationAppointmentStatus.Completed);
        var canConfirm = request.Status is InstallationRequestStatus.InProgress or InstallationRequestStatus.Scheduled
            && latest?.EvidenceFileId is not null;
        var (_, city) = InstallationJson.AddressLocation(request.AddressSnapshot);
        return new InstallationSummaryDto(
            request.Id,
            request.RequestNumber,
            request.Status.ToString(),
            request.ProductSummary,
            city,
            request.CreatedAt,
            appointment,
            canReschedule,
            canConfirm);
    }

    private static StatusEventDto ToStatusEvent(AuditLog audit)
    {
        string? status = null;
        string? note = null;
        if (!string.IsNullOrWhiteSpace(audit.Data))
        {
            try
            {
                using var document = JsonDocument.Parse(audit.Data);
                if (document.RootElement.TryGetProperty("status", out var statusElement))
                {
                    status = statusElement.GetString();
                }

                if (document.RootElement.TryGetProperty("note", out var noteElement))
                {
                    note = noteElement.GetString();
                }
            }
            catch (JsonException)
            {
                // A legacy or malformed audit row still appears with its action as the status.
            }
        }

        status ??= audit.Action switch
        {
            "InstallationRequested" => InstallationRequestStatus.Requested.ToString(),
            "InstallationAssigned" => InstallationRequestStatus.Assigned.ToString(),
            "InstallationRescheduled" => InstallationRequestStatus.Assigned.ToString(),
            "InstallationStarted" => InstallationRequestStatus.InProgress.ToString(),
            "InstallationEvidenceRecorded" => InstallationRequestStatus.InProgress.ToString(),
            "InstallationConfirmed" => InstallationRequestStatus.Completed.ToString(),
            "InstallationFailed" => InstallationRequestStatus.Failed.ToString(),
            _ => audit.Action,
        };

        return new StatusEventDto(audit.CreatedAt, status, audit.ActorRole, note);
    }
}
