using System.Globalization;
using System.Text;
using System.Text.Json;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog.Governance;

/// <summary>
/// The one place that resolves the vendor's company and the product slug. Every vendor handler
/// calls it, so a company id can only ever come from the validated session context (INV-03).
/// </summary>
internal static class GovernanceSupport
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The caller's company. `forWriting` also requires an approved, unpaused company and an
    /// owner/manager membership; a read works in every company state, as the profile read does.
    /// </summary>
    public static async Task<Company> RequireCompanyAsync(
        ICallerContextAccessor callerAccessor,
        ICompanyStore companies,
        CancellationToken cancellationToken,
        bool forWriting)
    {
        var caller = callerAccessor.Caller ?? throw new ForbiddenException();
        var companyId = caller.RequireActiveCompanyId();

        var company = await companies.FindByIdAsync(companyId, cancellationToken)
            ?? throw new NotFoundException();

        if (!forWriting)
        {
            return company;
        }

        if (caller.CompanyRole is not (CompanyMembershipRole.Owner or CompanyMembershipRole.Manager))
        {
            throw new ForbiddenException();
        }

        if (!company.CanSell)
        {
            throw new BusinessRuleException(ErrorCodes.CompanyNotActive);
        }

        return company;
    }

    /// <summary>Lowercase snake-ish slug from the English name, with a numeric suffix when taken.</summary>
    public static async Task<string> UniqueSlugAsync(
        ICatalogGovernanceStore store,
        string nameEn,
        string fallbackPrefix,
        CancellationToken cancellationToken)
    {
        var slug = Slug(nameEn, fallbackPrefix);

        for (var attempt = 1; attempt <= 20; attempt++)
        {
            var candidate = attempt == 1 ? slug : $"{slug}-{attempt}";
            if (!await store.SlugExistsAsync(candidate, cancellationToken))
            {
                return candidate;
            }
        }

        return $"{slug}-{Guid.NewGuid():N}"[..Math.Min(60, slug.Length + 33)];
    }

    public static string Slug(string value, string fallbackPrefix)
    {
        var builder = new StringBuilder(value.Trim().ToLowerInvariant().Length);
        var lastDash = false;

        foreach (var character in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                lastDash = false;
            }
            else if (!lastDash && builder.Length > 0)
            {
                builder.Append('-');
                lastDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');

        return slug.Length == 0 ? $"{fallbackPrefix}-{Guid.NewGuid():N}"[..Math.Min(40, fallbackPrefix.Length + 33)] : slug;
    }

    /// <summary>Store the reviewer's reason as JSON so both languages and the code survive.</summary>
    public static string ReasonJson(string code, string ar, string en, IReadOnlyCollection<string>? fieldPaths) =>
        JsonSerializer.Serialize(new { code, ar, en, fieldPaths = fieldPaths ?? [] }, JsonOptions);

    public static string? ReasonEn(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(notes);

            return document.RootElement.TryGetProperty("en", out var value) ? value.GetString() : notes;
        }
        catch (JsonException)
        {
            return notes;
        }
    }

    /// <summary>A review request in a state that blocks another submission for the same product.</summary>
    public static bool BlocksSubmission(ProductReviewRequestStatus status) =>
        status is ProductReviewRequestStatus.Pending;

    public static string Money(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture);
}
