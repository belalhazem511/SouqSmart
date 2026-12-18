using System.Globalization;
using System.Text.Json;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Models;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Consultations;

public sealed record ConsultationSlotInput(DateOnly Date, TimeOnly From, TimeOnly To);

public sealed record ConsultationContactInput(string? Name, string? Phone);

public sealed record ConsultationSlotDto(DateOnly Date, TimeOnly From, TimeOnly To);

public sealed record ConsultationContactDto(string Name, string Phone);

public sealed record ConsultationSummaryDto(
    Guid Id,
    string Reference,
    string Topic,
    string Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? ScheduledAt,
    string? ConsultantName,
    bool CanCancel);

public sealed record ConsultationConsultantDto(string DisplayName, string? Phone);

public sealed record ConsultationOutcomeDto(string? SummaryAr, string? SummaryEn);

public sealed record ConsultationDetailDto(
    Guid Id,
    string Reference,
    string Topic,
    string Description,
    string Status,
    string Channel,
    ConsultationContactDto Contact,
    IReadOnlyList<ConsultationSlotDto> PreferredSlots,
    DateTimeOffset? ScheduledAt,
    ConsultationConsultantDto? Consultant,
    string? NotesAr,
    string? NotesEn,
    IReadOnlyList<DocumentRefDto> Attachments,
    ConsultationOutcomeDto? Outcome,
    IReadOnlyList<StatusEventDto> History,
    bool CanCancel);

internal static class ConsultationJson
{
    private sealed record StoredSlot(string Date, string From, string To);

    public static string SerializeSlots(IReadOnlyList<ConsultationSlotInput>? slots) =>
        JsonSerializer.Serialize((slots ?? []).Select(slot => new StoredSlot(
            slot.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            slot.From.ToString("HH:mm", CultureInfo.InvariantCulture),
            slot.To.ToString("HH:mm", CultureInfo.InvariantCulture))));

    public static IReadOnlyList<ConsultationSlotDto> ParseSlots(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            var stored = JsonSerializer.Deserialize<List<StoredSlot>>(json) ?? [];
            return stored.Select(item => new ConsultationSlotDto(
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

    public static string StatusData(ConsultationRequestStatus status, string? note = null) =>
        JsonSerializer.Serialize(new { status = status.ToString(), note });
}

internal static class ConsultationRules
{
    public static void ValidateSlots(IReadOnlyList<ConsultationSlotInput>? slots)
    {
        if (slots is null) return;
        if (slots.Count > 5) throw new BusinessRuleException(ErrorCodes.ValidationError);
        foreach (var slot in slots)
        {
            if (slot.From >= slot.To) throw new BusinessRuleException(ErrorCodes.ValidationError);
        }
    }

    public static bool CanCancel(ConsultationRequest request) =>
        request.Status is ConsultationRequestStatus.Requested or ConsultationRequestStatus.Scheduled;
}

internal static class ConsultationDetailBuilder
{
    public static async Task<ConsultationDetailDto> BuildAsync(
        IConsultationStore store,
        IFileAssetStore files,
        ConsultationRequest request,
        CancellationToken cancellationToken)
    {
        var slots = ConsultationJson.ParseSlots(request.PreferredSlots);
        ConsultationConsultantDto? consultant = null;
        if (request.AssignedToUserId is { } consultantId)
        {
            var user = await store.FindUserAsync(consultantId, cancellationToken);
            if (user is not null)
            {
                var revealPhone = request.Status is ConsultationRequestStatus.Scheduled
                    or ConsultationRequestStatus.Completed
                    or ConsultationRequestStatus.NoShow;
                consultant = new ConsultationConsultantDto(user.DisplayName, revealPhone ? user.Phone : null);
            }
        }

        var attachments = new List<DocumentRefDto>();
        foreach (var id in ConsultationJson.ParseGuids(request.AttachmentFileIds).Distinct())
        {
            var asset = await files.FindAsync(id, cancellationToken);
            if (asset is not null)
            {
                attachments.Add(new DocumentRefDto(
                    asset.Id,
                    asset.Purpose,
                    asset.FileName,
                    asset.MimeType,
                    asset.ScanStatus.ToString(),
                    asset.CreatedAt));
            }
        }

        var audits = await store.ListAuditAsync(nameof(ConsultationRequest), request.Id, 50, cancellationToken);
        var history = audits
            .OrderBy(audit => audit.CreatedAt)
            .ThenBy(audit => audit.Id)
            .Select(ToStatusEvent)
            .ToArray();

        var outcome = request.OutcomeSummaryAr is null && request.OutcomeSummaryEn is null
            ? null
            : new ConsultationOutcomeDto(request.OutcomeSummaryAr, request.OutcomeSummaryEn);

        return new ConsultationDetailDto(
            request.Id,
            request.RequestNumber,
            request.Topic.ToString(),
            request.Description,
            request.Status.ToString(),
            request.Channel.ToString(),
            new ConsultationContactDto(request.ContactName, request.ContactPhone),
            slots,
            request.ScheduledAt,
            consultant,
            request.VisibleNotesAr,
            request.VisibleNotesEn,
            attachments,
            outcome,
            history,
            ConsultationRules.CanCancel(request));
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
                // Keep the audit action as a fallback label.
            }
        }

        status ??= audit.Action switch
        {
            "ConsultationRequested" => ConsultationRequestStatus.Requested.ToString(),
            "ConsultationScheduled" => ConsultationRequestStatus.Scheduled.ToString(),
            "ConsultationCompleted" => ConsultationRequestStatus.Completed.ToString(),
            "ConsultationCancelled" => ConsultationRequestStatus.Cancelled.ToString(),
            "ConsultationExpired" => ConsultationRequestStatus.Expired.ToString(),
            _ => audit.Action,
        };

        return new StatusEventDto(audit.CreatedAt, status, audit.ActorRole, note);
    }
}
