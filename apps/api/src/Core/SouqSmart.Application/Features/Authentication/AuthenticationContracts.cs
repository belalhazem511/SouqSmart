namespace SouqSmart.Application.Features.Authentication;

/// <summary>Who the caller is, as the contract's `IdentityDto` describes it.</summary>
public sealed record IdentityDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyCollection<string> Roles,
    string ActiveRole,
    string AccountType,
    string PreferredLocale,
    bool EmailVerified,
    bool TwoFactorEnabled,
    IReadOnlyCollection<string> Permissions);

/// <summary>Session metadata. Never contains the credential.</summary>
public sealed record SessionDto(Guid SessionId, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt, string ActiveRole);

public sealed record AuthLinksDto(bool? VerifyEmail, bool? TwoFactorRequired, Guid? ChallengeId);

public sealed record AuthResultDto(IdentityDto User, SessionDto? Session, AuthLinksDto Links);

/// <summary>
/// Handler result. The cookie value travels beside the body, never inside it, so it
/// cannot leak through a response log or a frontend store.
/// </summary>
public sealed record AuthOutcome(AuthResultDto Body, string? SessionToken);
