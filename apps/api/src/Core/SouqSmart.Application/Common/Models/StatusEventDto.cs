namespace SouqSmart.Application.Common.Models;

/// <summary>A bounded timeline entry derived from the append-only audit log.</summary>
public sealed record StatusEventDto(
    DateTimeOffset At,
    string Status,
    string? Actor = null,
    string? Note = null);
