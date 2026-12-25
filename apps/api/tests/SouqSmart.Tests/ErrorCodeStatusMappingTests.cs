using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using SouqSmart.API.Middlewares;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests;

/// <summary>
/// Meta-test over the whole error-code catalog. Every constant in <see cref="ErrorCodes"/> must have
/// an explicit entry in the middleware status map, so no business code can silently fall through to
/// 500 SERVER_ERROR. Where the contract states the HTTP status for a code, the mapped status must
/// equal it (docs/backend/02-api-contract.md §5.1–5.2, §8; contracts/orders-payments.md webhook row;
/// contracts/customer-services.md notification read; 04-acceptance-matrix.md CSRF row).
/// </summary>
public sealed class ErrorCodeStatusMappingTests
{
    private static readonly FieldInfo StatusField = typeof(GlobalExceptionHandlingMiddleware)
        .GetField("StatusByCode", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("GlobalExceptionHandlingMiddleware.StatusByCode was not found.");

    private static IReadOnlyDictionary<string, int> StatusMap() =>
        (Dictionary<string, int>)StatusField.GetValue(null)!;

    private static string[] Catalog() =>
        typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(code => code, StringComparer.Ordinal)
            .ToArray();

    /// <summary>Codes for which the contract states the HTTP status.</summary>
    private static readonly Dictionary<string, int> ContractStatuses = new(StringComparer.Ordinal)
    {
        [ErrorCodes.ValidationError] = 400,
        [ErrorCodes.BadRequest] = 400,
        [ErrorCodes.Unauthorized] = 401,
        [ErrorCodes.Forbidden] = 403,
        [ErrorCodes.NotFound] = 404,
        [ErrorCodes.Conflict] = 409,
        [ErrorCodes.RouteNotFound] = 404,
        [ErrorCodes.ServerError] = 500,
        [ErrorCodes.RateLimited] = 429,
        [ErrorCodes.IdempotencyKeyReused] = 409,
        [ErrorCodes.IdempotencyInProgress] = 409,
        [ErrorCodes.ConcurrencyConflict] = 412,
        [ErrorCodes.PreconditionRequired] = 428,
        [ErrorCodes.UnsupportedMediaType] = 415,
        [ErrorCodes.PayloadTooLarge] = 413,
        [ErrorCodes.InvalidCursor] = 400,
        [ErrorCodes.InvalidSort] = 400,
        [ErrorCodes.InvalidFilter] = 400,
        [ErrorCodes.FeatureDisabled] = 403,
        [ErrorCodes.PolicyTbd] = 403,
        // CSRF failure answers 403 (04-acceptance-matrix.md AUTHZ row; CsrfMiddleware writes 403 directly).
        [ErrorCodes.CsrfFailed] = 403,
        // Marking another user's notification is 404, never 403 (contracts/customer-services.md, INV-02).
        [ErrorCodes.NotificationNotOwned] = 404,
        // Unknown webhook event is logged and still acknowledged with 200 (contracts/orders-payments.md).
        [ErrorCodes.WebhookEventUnknown] = 200,
    };

    [Fact]
    public void Every_error_code_in_the_catalog_has_an_explicit_HTTP_status_mapping()
    {
        var catalog = Catalog();
        catalog.Length.Should().BeGreaterThan(80, "the catalog holds every slice's codes");

        var map = StatusMap();
        var unmapped = catalog.Where(code => !map.ContainsKey(code)).ToArray();

        unmapped.Should().BeEmpty(
            "every catalog code needs an explicit status; none may fall through to 500 SERVER_ERROR");
    }

    [Fact]
    public void Mapped_status_matches_the_contract_status_for_every_code_where_the_contract_states_one()
    {
        var map = StatusMap();

        foreach (var (code, expected) in ContractStatuses)
        {
            map.Should().ContainKey(code, "the contract states an HTTP status for {0}", code);
            map[code].Should().Be(expected, "the contract states HTTP {0} for {1}", expected, code);
        }
    }

    [Fact]
    public void No_catalog_code_is_mapped_to_500_except_SERVER_ERROR()
    {
        var map = StatusMap();
        var catalog = Catalog();

        map.Where(pair => pair.Value == StatusCodes.Status500InternalServerError)
            .Select(pair => pair.Key)
            .Should().Equal(ErrorCodes.ServerError);

        catalog.All(code => map[code] >= 200 && map[code] < 600).Should().BeTrue();
        map.Keys.Should().OnlyContain(code => catalog.Contains(code),
            "the status map must not carry codes that are not in the catalog");
    }

    [Fact]
    public void Typed_exception_codes_resolve_through_the_explicit_map_not_the_type_fallback()
    {
        // NotFoundException, BadRequestException, ConflictException, UnAuthorizedException and
        // ForbiddenException carry these codes; each one has an explicit entry now, so changing the
        // fallback type order cannot change their HTTP status.
        var map = StatusMap();
        map[ErrorCodes.NotFound].Should().Be(404);
        map[ErrorCodes.BadRequest].Should().Be(400);
        map[ErrorCodes.Conflict].Should().Be(409);
        map[ErrorCodes.Unauthorized].Should().Be(401);
        map[ErrorCodes.Forbidden].Should().Be(403);
        map[ErrorCodes.RouteNotFound].Should().Be(404);
    }
}
