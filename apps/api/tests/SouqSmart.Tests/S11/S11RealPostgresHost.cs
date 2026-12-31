using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Security;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S11;

/// <summary>
/// A real WebApplicationFactory against a real disposable local PostgreSQL database.
/// The database is created from SOUQSMART_TEST_DATABASE (maintenance connection), migrated from
/// zero, and dropped at the end. No store is replaced: every HTTP call runs the real handlers,
/// the real authorization behavior, the real middleware and the real EF Core stores.
/// Sessions are created directly in the database so no verification-code flow is needed.
/// </summary>
public sealed class S11RealPostgresHost : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SpaOrigin = "http://localhost:5173";

    /// <summary>Real time by default; a single test may freeze it around its own HTTP calls.</summary>
    public SwitchableClock Clock { get; } = new();

    private string _maintenanceConnectionString = null!;

    private string _databaseName = null!;

    public string ConnectionString { get; private set; } = null!;

    public DbContextOptions<SouqSmartDbContext> Options { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable(PostgresFixture.Variable);
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                $"{PostgresFixture.Variable} is not set. The S11 HTTP tests need a disposable local PostgreSQL server; " +
                "without it the routes are NOT verified.");
        }

        var builder = new NpgsqlConnectionStringBuilder(configured) { SslMode = SslMode.Disable };
        if (!IsLocal(builder.Host))
        {
            throw new InvalidOperationException("REMOTE database refused: the S11 HTTP tests use only a disposable local PostgreSQL.");
        }

        Console.WriteLine("LOCAL");

        _maintenanceConnectionString = builder.ConnectionString;
        _databaseName = $"souqsmart_s11http_{Guid.NewGuid():N}"[..31];

        await using (var connection = new NpgsqlConnection(_maintenanceConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{_databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        ConnectionString = new NpgsqlConnectionStringBuilder(_maintenanceConnectionString)
        {
            Database = _databaseName,
            SslMode = SslMode.Disable,
        }.ConnectionString;

        Options = new DbContextOptionsBuilder<SouqSmartDbContext>().UseNpgsql(ConnectionString).Options;

        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        // The host must resolve exactly this local database. Set the runtime variable explicitly
        // (a local host check already passed) before the host builds its DbContext.
        Environment.SetEnvironmentVariable("DATABASE_URL", ConnectionString);
        Environment.SetEnvironmentVariable("DIRECT_URL", ConnectionString);

        // Start the host once so configuration is available.
        _ = CreateClient();
    }

    private static bool IsLocal(string? host) =>
        string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
        || string.Equals(host, "localhost", StringComparison.Ordinal)
        || string.Equals(host, "::1", StringComparison.Ordinal);

    public new async Task DisposeAsync()
    {
        Dispose(true);
        NpgsqlConnection.ClearAllPools();

        await using var connection = new NpgsqlConnection(_maintenanceConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DATABASE_URL"] = ConnectionString,
            ["DIRECT_URL"] = ConnectionString,
            ["Auth:CookieSecure"] = "false",
            ["Web:AllowedOrigins:0"] = SpaOrigin,
            ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
            ["RateLimits:Ip:Burst"] = "100000",
            ["RateLimits:Account:Burst"] = "100000",
            ["RateLimits:CatalogRead:Burst"] = "100000",
            ["RateLimits:CatalogSearch:Burst"] = "100000",
            ["RateLimits:Writes:Burst"] = "100000",
            ["RateLimits:Fallback:Burst"] = "100000",
            ["RateLimits:InstallationCreate:Burst"] = "100000",
            ["RateLimits:InstallationWrite:Burst"] = "100000",
            ["RateLimits:SupportTicketCreate:Burst"] = "100000",
            ["RateLimits:MessageWrite:Burst"] = "100000",
            ["RateLimits:CartWrite:Burst"] = "100000",
            ["RateLimits:CouponApply:Burst"] = "100000",
            ["RateLimits:Checkout:Burst"] = "100000",
            ["RateLimits:PaymentWrite:Burst"] = "100000",
            ["RateLimits:Webhook:Burst"] = "100000",
            // Test-only webhook secret: the real HMAC verifier runs against this constant.
            ["Payments:Webhook:Secret"] = "s11-webhook-secret",
            ["Payments:Webhook:Providers:0"] = "test",
            ["Payments:Webhook:ToleranceSeconds"] = "300",
        }));

        // Pin the DbContext to this test database explicitly. Other test hosts set the process
        // environment variable in parallel; DI replacement keeps every S11 request on the
        // disposable local database and never on another connection string.
        builder.ConfigureTestServices(services =>
        {
            Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.RemoveAll<DbContextOptions<SouqSmartDbContext>>(services);
            services.AddDbContext<SouqSmartDbContext>(options => options.UseNpgsql(ConnectionString));
            Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.RemoveAll<IClock>(services);
            services.AddSingleton<IClock>(Clock);
        });
    }

    public SouqSmartDbContext CreateContext() => new(Options);

    /// <summary>Creates a user with the given roles and an active session cookie, returned as an HTTP client.</summary>
    public async Task<TestActor> ActorAsync(string[] roles, Guid? activeCompanyId = null, WebApplicationFactory<Program>? factory = null)
    {
        await using var db = CreateContext();
        var now = DateTimeOffset.UtcNow;
        var tag = Guid.NewGuid().ToString("N");
        var email = $"s11-{tag}@example.com";
        var user = UserAccount.Register(email, "hash", "Test", "Person", AccountType.Individual, "en", now);
        db.UserAccounts.Add(user);
        foreach (var role in roles)
        {
            db.UserRoles.Add(UserRole.Assign(user.Id, RolesSeed.IdFor(role), now));
            if (role == RoleCodes.Customer)
            {
                db.CustomerProfiles.Add(CustomerProfile.Create(user.Id, "عميل", "Test Person", now));
            }
        }

        var rawToken = $"s11token{Guid.NewGuid():N}";
        var activeRole = roles.Contains(RoleCodes.Admin) ? RoleCodes.Admin
            : roles.Contains(RoleCodes.Staff) ? RoleCodes.Staff
            : activeCompanyId is not null && roles.Contains(RoleCodes.Vendor) ? RoleCodes.Vendor
            : RoleCodes.Customer;
        var session = Session.Start(user.Id, new SessionTokenService().HashSessionToken(rawToken), activeRole, now, TimeSpan.FromDays(1), null, "tests");
        if (activeCompanyId is { } cid && activeRole == RoleCodes.Vendor)
        {
            session.SetActiveCompany(cid, now);
        }

        db.Sessions.Add(session);
        await db.SaveChangesAsync();

        var csrf = "csrf-" + Guid.NewGuid().ToString("N");
        var client = (factory ?? this).CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"ss_session={rawToken}; ss_csrf={csrf}");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf);
        client.DefaultRequestHeaders.Add("Origin", SpaOrigin);
        return new TestActor(user.Id, client, csrf, rawToken);
    }

    public HttpClient Anonymous()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", SpaOrigin);
        return client;
    }

    /// <summary>Seeds a vendor company, its owner user and an active company membership.</summary>
    public async Task<(TestActor Owner, Guid CompanyId)> CompanyAsync()
    {
        await using var db = CreateContext();
        var now = DateTimeOffset.UtcNow;
        var tag = Guid.NewGuid().ToString("N")[..10];
        var type = CompanyType.Create(Guid.NewGuid(), $"s11-type-{tag}", "بائع", "Seller");
        db.CompanyTypes.Add(type);
        var company = Company.CreateDraft($"s11-co-{tag}", "بائع", $"Seller {tag}", "بائع", $"Seller {tag}",
            type.Id, $"s11-co-{tag}@example.com", "+201000000001", null, null, now);
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        var owner = await ActorAsync([RoleCodes.Customer, RoleCodes.Vendor], company.Id);
        db.CompanyMemberships.Add(CompanyMembership.Owner(company.Id, owner.UserId, now));
        await db.SaveChangesAsync();
        return (owner, company.Id);
    }

    /// <summary>Seeds a delivered order with one item of the given quantity, a product and a variant.</summary>
    public async Task<OrderSeed> DeliveredOrderAsync(Guid customerUserId, Guid companyId, int quantity = 2, bool delivered = true)
    {
        await using var db = CreateContext();
        var now = DateTimeOffset.UtcNow;
        var tag = Guid.NewGuid().ToString("N");
        var profile = await db.CustomerProfiles.FirstAsync(p => p.UserId == customerUserId);
        var category = Category.Create(null, $"cat-{tag}"[..30], "تصنيف", "Category", null, null, null, 0, now);
        db.Categories.Add(category);
        var product = Product.Create($"prod-{tag}", "منتج", $"Product {tag[..8]}", "وصف", "Short", "وصف كامل", "Full description", null, category.Id, companyId, now);
        db.Products.Add(product);
        var variant = ProductVariant.Create(product.Id, $"SKU-{tag}"[..20], "افتراضي", "Default", null, null, null, null, null, null, true, now);
        db.ProductVariants.Add(variant);
        product.Publish(true, true, now);

        var order = Order.Create($"SS11-{tag}"[..16], customerUserId, profile.Id, "EGP", 100m * quantity, 0m, 0m, 0m, 100m * quantity,
            null, null, "{}", null, null, null, now);
        if (delivered)
        {
            order.SetStatus(OrderStatus.Delivered, now);
        }

        var vendorOrder = VendorOrder.Create(order.Id, companyId, $"VO11-{tag}"[..16], "EGP", 100m * quantity, 0m, 0m, 0m, 0m, 100m * quantity, 100m * quantity, now);
        vendorOrder.SetStatus(delivered ? VendorOrderStatus.Delivered : VendorOrderStatus.Shipped, now);
        var item = OrderItem.Create(order.Id, vendorOrder.Id, null, product.Id, variant.Id, "منتج", "Product", "افتراضي", "Default",
            $"SKU-{tag}"[..20], "{}", 100m, quantity, 0m, null, 0m, null, 0m, 100m * quantity, "EGP");
        db.Orders.Add(order);
        db.VendorOrders.Add(vendorOrder);
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();
        return new OrderSeed(order.Id, item.Id, product.Id, companyId);
    }
}

/// <summary>Test clock: passes through to real time unless one test freezes it.</summary>
public sealed class SwitchableClock : IClock
{
    private DateTimeOffset? _frozen;

    public DateTimeOffset UtcNow => _frozen ?? DateTimeOffset.UtcNow;

    public void Freeze(DateTimeOffset now) => _frozen = now;

    public void Unfreeze() => _frozen = null;
}

public sealed record TestActor(Guid UserId, HttpClient Client, string Csrf, string RawToken);

public sealed record OrderSeed(Guid OrderId, Guid ItemId, Guid ProductId, Guid CompanyId);

public static class S11Http
{
    public static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, object? body = null, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return client.SendAsync(request);
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    public static async Task<string?> CodeOf(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        try
        {
            return JsonDocument.Parse(text).RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
