using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;

namespace SouqSmart.Tests.S1;

/// <summary>
/// Proves the shipped shape without a database: the model has exactly the 20 planned tables
/// (S1 + S2), the role seed carries `Staff`, and the host serves exactly the 38 routes of the
/// two implemented slices — no route from a later slice has slipped in.
/// </summary>
public sealed class SchemaAndRoutesTests : IClassFixture<S1TestHost>
{
    private static readonly string[] ExpectedTables =
    [
        "user_accounts",
        "roles",
        "user_roles",
        "sessions",
        "verification_tokens",
        "customer_profiles",
        "business_profiles",
        "addresses",
        "audit_logs",
        "system_settings",
        "notifications",
        "file_assets",
        "two_factor_recovery_codes",
        "companies",
        "company_types",
        "company_memberships",
        "company_documents",
        "company_badges",
        "service_areas",
        "company_approval_reviews",
    ];

    private static readonly string[] ExpectedRoutes =
    [
        "api/v1/auth/register",
        "api/v1/auth/login",
        "api/v1/auth/google",
        "api/v1/auth/verify-email",
        "api/v1/auth/resend-code",
        "api/v1/auth/forgot-password",
        "api/v1/auth/reset-password",
        "api/v1/auth/2fa/setup",
        "api/v1/auth/2fa/enable",
        "api/v1/auth/verify-2fa",
        "api/v1/auth/recover-2fa",
        "api/v1/auth/logout",
        "api/v1/auth/me",
        "api/v1/account/profile",
        "api/v1/account/profile",
        "api/v1/account/switch-role",
        "api/v1/account/deactivate",
        "api/v1/account/addresses",
        "api/v1/account/addresses",
        "api/v1/account/addresses/{id:guid}",
        "api/v1/account/addresses/{id:guid}",
        "api/v1/notifications",
        "api/v1/notifications/{id:guid}/read",
        "api/v1/companies",
        "api/v1/companies/{id}",
        "api/v1/vendor/profile",
        "api/v1/vendor/profile",
        "api/v1/vendor/documents",
        "api/v1/vendor/application",
        "api/v1/vendor/application/reopen",
        "api/v1/admin/companies",
        "api/v1/admin/companies",
        "api/v1/admin/companies/{id:guid}/approve",
        "api/v1/admin/companies/{id:guid}/reject",
        "api/v1/admin/companies/{id:guid}/status",
        "api/v1/files/uploads",
        "api/v1/files/uploads/{id:guid}/complete",
        "api/v1/files/{id:guid}",
    ];

    private readonly S1TestHost _host;

    public SchemaAndRoutesTests(S1TestHost host) => _host = host;

    [Fact]
    public void Model_has_exactly_the_twenty_shipped_tables()
    {
        using var db = CreateContext();
        var tables = db.Model.GetEntityTypes().Select(type => type.GetTableName()).OfType<string>().ToArray();

        tables.Should().BeEquivalentTo(ExpectedTables);
    }

    [Fact]
    public void Role_seed_carries_the_staff_role_from_a9()
    {
        using var db = CreateContext();
        // EF 10 keeps seed values in the design-time model only.
        var designTimeModel = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var seed = designTimeModel.FindEntityType(typeof(Role))!.GetSeedData().ToArray();

        seed.Should().HaveCount(RolesSeed.Rows.Count);

        var seededValues = seed
            .SelectMany(row => row.Values.Select(value => value as string))
            .OfType<string>()
            .ToArray();

        seededValues.Should().Contain(RoleCodes.Staff);
        seededValues.Should().Contain(RoleCodes.Customer);
        seededValues.Should().Contain(RoleCodes.Admin);
    }

    [Fact]
    public void Sessions_store_only_a_token_hash_and_one_default_address_is_enforced()
    {
        using var db = CreateContext();

        var sessionIndexes = db.Model.FindEntityType(typeof(Session))!.GetIndexes().ToArray();
        sessionIndexes.Should().Contain(index => index.IsUnique
            && index.Properties.Any(property => property.Name == nameof(Session.TokenHash)));

        var addressIndex = db.Model.FindEntityType(typeof(Address))!.GetIndexes()
            .Single(index => index.GetDatabaseName() == "ux_addresses_default_shipping");

        addressIndex.IsUnique.Should().BeTrue();
        addressIndex.GetFilter().Should().Contain("is_default_shipping");
    }

    [Fact]
    public void Host_serves_exactly_the_thirty_eight_shipped_routes()
    {
        var endpoints = _host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .OfType<string>()
            .Where(route => route.StartsWith("api/v1/auth", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/account", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/notifications", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/companies", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/vendor", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/companies", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/files", StringComparison.Ordinal))
            .ToArray();

        endpoints.Should().BeEquivalentTo(ExpectedRoutes);
    }

    [Fact]
    public void No_route_from_a_later_slice_is_served()
    {
        var routes = _host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .OfType<string>()
            .ToArray();

        // S2 serves `/companies`, `/vendor`, `/admin/companies` and `/files`; S3 and later must not appear.
        routes.Should().NotContain(route => route.StartsWith("api/v1/products", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/orders", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/cart", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/brands", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/categories", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/quotations", StringComparison.Ordinal));
    }

    [Fact]
    public void Health_and_documentation_routes_are_still_served()
    {
        var routes = _host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .OfType<string>()
            .ToArray();

        routes.Should().Contain("/api/v1/health");
        routes.Should().Contain("/api/v1/health/ready");
    }

    private static SouqSmartDbContext CreateContext()
    {
        // A model build never opens a connection.
        var options = new DbContextOptionsBuilder<SouqSmartDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=19999;Database=model_only;Username=model;Password=model")
            .Options;

        return new SouqSmartDbContext(options);
    }
}
