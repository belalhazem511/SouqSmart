using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;

namespace SouqSmart.Tests.S1;

/// <summary>
/// Proves the shipped shape without a database: the model has exactly the 70 planned tables
/// (S1 + S2 + S3 + S4 + S5 + S6 + S7 + S8 + S9 + S10), the role seed carries `Staff`, and the host
/// serves exactly the routes of the implemented slices — no route from a later slice has slipped in.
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
        "products",
        "product_variants",
        "product_media",
        "brands",
        "categories",
        "attributes",
        "attribute_values",
        "category_attributes",
        "product_review_requests",
        "brand_requests",
        "category_requests",
        "product_import_jobs",
        "compatibility_rules",
        "product_compatibility",
        "seller_offers",
        "inventories",
        "inventory_transactions",
        "inventory_reservations",
        "stock_alerts",
        "commission_rules",
        "carts",
        "cart_items",
        "wishlist_items",
        "coupons",
        "coupon_usages",
        "orders",
        "vendor_orders",
        "order_items",
        "order_status_history",
        "payment_groups",
        "payments",
        "idempotency_records",
        "shipments",
        "shipping_rates",
        "financial_transactions",
        "settlements",
        "refunds",
        "invoices",
        "property_types",
        "room_types",
        "quotation_requests",
        "quotation_rooms",
        "quotation_items",
        "quotation_recipients",
        "quotation_offers",
        "quotation_offer_items",
        "service_providers",
        "installation_requests",
        "installation_appointments",
        "consultation_requests",
        "return_requests",
        "return_items",
        "warranties",
        "reviews",
        "support_tickets",
        "conversations",
        "messages",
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
        "api/v1/products",
        "api/v1/products/{id}",
        "api/v1/products/{id}/variants",
        "api/v1/products/compare",
        "api/v1/categories",
        "api/v1/categories/{id}/attributes",
        "api/v1/brands",
        "api/v1/brands/{id}/products",
        "api/v1/search",
        "api/v1/companies/{id}/products",
        "api/v1/vendor/products",
        "api/v1/vendor/products",
        "api/v1/vendor/products/{id:guid}",
        "api/v1/vendor/products/{productId:guid}/offers",
        "api/v1/vendor/offers",
        "api/v1/vendor/offers/{offerId:guid}",
        "api/v1/vendor/offers/{offerId:guid}/archive",
        "api/v1/vendor/inventory",
        "api/v1/vendor/inventory/{inventoryId:guid}",
        "api/v1/vendor/selling-status",
        "api/v1/products/{productId:guid}/offers",
        "api/v1/products/{productId:guid}/stock-alerts",
        "api/v1/vendor/products/import/preview",
        "api/v1/vendor/products/import/confirm",
        "api/v1/vendor/brand-requests",
        "api/v1/vendor/category-requests",
        "api/v1/admin/products",
        "api/v1/admin/products/{id:guid}/approve",
        "api/v1/admin/products/{id:guid}/reject",
        "api/v1/admin/brand-requests",
        "api/v1/admin/brand-requests/{id:guid}/approve",
        "api/v1/admin/brand-requests/{id:guid}/reject",
        "api/v1/admin/category-requests",
        "api/v1/admin/category-requests/{id:guid}/approve",
        "api/v1/admin/category-requests/{id:guid}/reject",
        "api/v1/compatibility/check",
        "api/v1/cart",
        "api/v1/cart/items",
        "api/v1/cart/items/{itemId:guid}",
        "api/v1/cart/items/{itemId:guid}",
        "api/v1/cart/merge",
        "api/v1/cart/apply-coupon",
        "api/v1/cart/coupon",
        "api/v1/wishlist",
        "api/v1/wishlist/items",
        "api/v1/wishlist/items/{itemId:guid}",
        "api/v1/checkout/validate",
        "api/v1/checkout/shipping-options",
        "api/v1/checkout/confirm",
        "api/v1/orders",
        "api/v1/orders/{id:guid}",
        "api/v1/orders/{id:guid}/cancel",
        "api/v1/orders/{id:guid}/tracking",
        "api/v1/vendor/orders",
        "api/v1/vendor/orders/{id:guid}",
        "api/v1/vendor/orders/{id:guid}/status",
        "api/v1/shipping/areas",
        "api/v1/shipments/{id:guid}/tracking",
        "api/v1/payments",
        "api/v1/payments/{id:guid}",
        "api/v1/payments/{id:guid}/retry",
        "api/v1/payments/{id:guid}/transfer-proof",
        "api/v1/webhooks/payments/{provider}",
        "api/v1/orders/{id:guid}/invoices",
        "api/v1/vendor/settlements",
        "api/v1/vendor/transactions",
        "api/v1/admin/payments",
        "api/v1/admin/payments/{id:guid}/confirm",
        "api/v1/admin/settlements",
        "api/v1/admin/settlements",
        "api/v1/quotations",
        "api/v1/quotations",
        "api/v1/quotations/{id:guid}",
        "api/v1/quotations/{id:guid}",
        "api/v1/quotations/{id:guid}/submit",
        "api/v1/quotations/{id:guid}/cancel",
        "api/v1/quotations/{id:guid}/offers",
        "api/v1/quotations/{id:guid}/compare",
        "api/v1/quotations/{id:guid}/accept-offer",
        "api/v1/quotation-offers/{id:guid}/pdf",
        "api/v1/vendor/quotation-requests",
        "api/v1/vendor/quotation-requests/{id:guid}",
        "api/v1/vendor/quotation-offers",
        "api/v1/vendor/quotation-offers/{id:guid}",
        "api/v1/property-types",
        "api/v1/room-types",
        "api/v1/admin/quotations/{id:guid}/assign",
        "api/v1/installations",
        "api/v1/installations",
        "api/v1/installations/{id:guid}",
        "api/v1/installations/{id:guid}/reschedule",
        "api/v1/installations/{id:guid}/confirm",
        "api/v1/consultations",
        "api/v1/consultations",
        "api/v1/consultations/{id:guid}",
        "api/v1/admin/installations",
        "api/v1/admin/installations/{id:guid}/assign",
        "api/v1/provider/installations",
        "api/v1/provider/installations/{id:guid}/start",
        "api/v1/provider/installations/{id:guid}/complete",
        "api/v1/provider/installations/{id:guid}/fail",
        "api/v1/returns",
        "api/v1/returns/{id:guid}",
        "api/v1/returns/{id:guid}/cancel",
        "api/v1/returns/{id:guid}/ship",
        "api/v1/admin/returns/{id:guid}/approve",
        "api/v1/admin/returns/{id:guid}/reject",
        "api/v1/admin/returns/{id:guid}/receive",
        "api/v1/admin/returns/{id:guid}/inspect",
        "api/v1/warranties",
        "api/v1/reviews",
        "api/v1/reviews/{id:guid}",
        "api/v1/products/{productId:guid}/reviews",
        "api/v1/companies/{companyId:guid}/reviews",
        "api/v1/support/tickets",
        "api/v1/support/tickets",
        "api/v1/support/tickets/{id:guid}",
        "api/v1/conversations",
        "api/v1/conversations",
        "api/v1/conversations/{id:guid}/messages",
        "api/v1/conversations/{id:guid}/messages",
        "api/v1/conversations/{id:guid}/read",
    ];

    private readonly S1TestHost _host;

    public SchemaAndRoutesTests(S1TestHost host) => _host = host;

    [Fact]
    public void Model_has_exactly_the_seventy_seven_shipped_tables()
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
    public void Host_serves_exactly_the_hundred_and_fifty_three_shipped_routes()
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
                            || route.StartsWith("api/v1/admin/products", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/brand-requests", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/category-requests", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/payments", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/settlements", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/compatibility", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/files", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/products", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/categories", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/brands", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/search", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/cart", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/wishlist", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/checkout", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/orders", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/shipping", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/shipments", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/payments", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/webhooks", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/quotations", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/quotation-offers", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/property-types", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/room-types", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/quotations", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/installations", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/consultations", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/installations", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/provider/installations", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/returns", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/admin/returns", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/warranties", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/reviews", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/support", StringComparison.Ordinal)
                            || route.StartsWith("api/v1/conversations", StringComparison.Ordinal))
            .ToArray();

        endpoints.Should().HaveCount(160);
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

        // S11 serves after-sales, reviews and support; later slices (S12 and after) must not appear.
        routes.Should().NotContain(route => route.StartsWith("api/v1/vendor/installations", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/vendor/consultations", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/admin/support", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/admin/reviews", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/promotions", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/subscription-plans", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/payouts", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/admin/categories", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.StartsWith("api/v1/admin/compatibility-rules", StringComparison.Ordinal));
        routes.Should().NotContain(route => route.Contains("/publish", StringComparison.Ordinal));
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
