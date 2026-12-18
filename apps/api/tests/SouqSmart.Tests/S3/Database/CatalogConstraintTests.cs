using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S3.Database;

/// <summary>
/// S3 behaviour that only PostgreSQL can prove: the eight catalog tables, the two partial
/// uniques of INV-12, the publication check, the trigram extension and the SQL functions the
/// filtering contract depends on — plus the real EF store's filter and cursor translation.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CatalogConstraintTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_s3_migration_created_the_eight_catalog_tables()
    {
        await using var db = fixture.CreateContext();

        var tables = await db.Database
            .SqlQuery<string>($"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
            .ToListAsync();

        tables.Should().Contain(
        [
            "products",
            "product_variants",
            "product_media",
            "brands",
            "categories",
            "attributes",
            "attribute_values",
            "category_attributes",
        ]);

        var applied = await db.Database
            .SqlQuery<string>($"SELECT \"MigrationId\" AS \"Value\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"")
            .ToListAsync();

        // One migration per slice: S1 (two), S2, S3, S4, the RLS hardening, S5, S6, S7 (two), S8, S9, the function-privilege hardening and S10.
        applied.Should().HaveCount(14);
        applied[^1].Should().EndWith("InstallationAndConsultation");
    }

    [Fact]
    public async Task The_migration_installs_the_trigram_extension_and_the_three_functions()
    {
        await using var db = fixture.CreateContext();

        var extensions = await db.Database
            .SqlQuery<string>($"SELECT extname AS \"Value\" FROM pg_extension")
            .ToListAsync();

        extensions.Should().Contain("pg_trgm");

        var functions = await db.Database
            .SqlQuery<string>($"SELECT proname AS \"Value\" FROM pg_proc WHERE proname LIKE 'catalog_%'")
            .ToListAsync();

        functions.Should().BeEquivalentTo(
            ["catalog_attribute_numeric", "catalog_attribute_text", "catalog_category_visible", "catalog_uuid_after"]);

        var numeric = await db.Database
            .SqlQuery<decimal?>($"SELECT catalog_attribute_numeric('{{\"storage\":\"256\"}}'::jsonb, 'storage') AS \"Value\"")
            .SingleAsync();

        numeric.Should().Be(256m);

        var notNumeric = await db.Database
            .SqlQuery<decimal?>($"SELECT catalog_attribute_numeric('{{\"storage\":\"big\"}}'::jsonb, 'storage') AS \"Value\"")
            .SingleAsync();

        notNumeric.Should().BeNull("a text value is not a number; the filter must never see a cast error");
    }

    [Fact]
    public async Task A_product_cannot_have_two_default_variants()
    {
        await using var db = fixture.CreateContext();
        var product = await SeedPublishedProductAsync(db, "two-defaults");

        db.ProductVariants.Add(Variant(product.Id, "SKU-A"));
        await db.SaveChangesAsync();

        db.ProductVariants.Add(Variant(product.Id, "SKU-B"));

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task A_product_cannot_have_two_primary_images()
    {
        await using var db = fixture.CreateContext();
        var product = await SeedPublishedProductAsync(db, "two-primary", withImage: false);
        var assetId = await SeedFileAssetAsync(db);

        db.ProductMedia.Add(Media(product.Id, assetId, primary: true));
        await db.SaveChangesAsync();

        db.ProductMedia.Add(Media(product.Id, assetId, primary: true));

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task A_slug_cannot_belong_to_two_products()
    {
        await using var db = fixture.CreateContext();
        var first = await SeedPublishedProductAsync(db, "same-slug");

        await db.SaveChangesAsync();

        var second = Product.Create("same-slug", "ثاني", "Second", "short", "short", "full", "full",
            null, first.CategoryId, null, Now);
        second.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(second);

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task The_database_refuses_a_published_product_without_both_languages()
    {
        await using var db = fixture.CreateContext();
        var category = Category.Create(null, "check-category", "تصنيف", "Check category", null, null, null, 0, Now);
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var act = async () => await db.Database.ExecuteSqlAsync($"""
            INSERT INTO products (id, slug, name_ar, name_en, category_id, status, published_at,
                is_featured, rating_average, rating_count, search_text, created_at, updated_at)
            VALUES ({Guid.NewGuid()}, 'incomplete', 'ناقص', 'Incomplete', {category.Id}, 'Published', now(),
                false, 0, 0, 'incomplete', now(), now())
            """);

        var error = await act.Should().ThrowAsync<PostgresException>();

        error.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        error.Which.ConstraintName.Should().Be("ck_products_published_complete");
    }

    [Fact]
    public async Task The_store_applies_one_variant_filters_and_the_cursor_on_postgresql()
    {
        await using var db = fixture.CreateContext();
        var category = Category.Create(null, "store-category", "تصنيف", "Store category", null, null, null, 0, Now);
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var first = Product.Create("store-first", "أول", "First phone", "short", "short", "full", "full",
            null, category.Id, null, Now);
        first.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now.AddHours(-2));
        db.Products.Add(first);

        db.ProductVariants.Add(ProductVariant.Create(first.Id, "STORE-1A", "أول", "First 128", null,
            new Dictionary<string, string> { ["color"] = "red", ["storage"] = "128" }, null, null, null, null, true, Now));
        db.ProductVariants.Add(ProductVariant.Create(first.Id, "STORE-1B", "أول", "First 256", null,
            new Dictionary<string, string> { ["color"] = "blue", ["storage"] = "256" }, null, null, null, null, false, Now));

        var second = Product.Create("store-second", "ثاني", "Second phone", "short", "short", "full", "full",
            null, category.Id, null, Now);
        second.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now.AddHours(-1));
        db.Products.Add(second);

        db.ProductVariants.Add(ProductVariant.Create(second.Id, "STORE-2", "ثاني", "Second 256", null,
            new Dictionary<string, string> { ["color"] = "blue", ["storage"] = "256" }, null, null, null, null, true, Now));

        await db.SaveChangesAsync();

        var store = new CatalogStore(db);

        var split = await store.ListProductsAsync(Query(
            attributes:
            [
                new AttributePredicate("color", AttributeOperator.Equal, ["red"]),
                new AttributePredicate("storage", AttributeOperator.GreaterOrEqual, ["256"]),
            ]), default);

        split.Items.Should().BeEmpty("the red variant is the 128 GB one; no single variant has both");

        var together = await store.ListProductsAsync(Query(
            attributes:
            [
                new AttributePredicate("color", AttributeOperator.Equal, ["blue"]),
                new AttributePredicate("storage", AttributeOperator.GreaterOrEqual, ["256"]),
            ]), default);

        together.Items.Select(row => row.Product.Slug).Should().BeEquivalentTo(["store-first", "store-second"]);

        var inList = await store.ListProductsAsync(Query(
            attributes: [new AttributePredicate("storage", AttributeOperator.In, ["128", "512"])]), default);

        inList.Items.Select(row => row.Product.Slug).Should().BeEquivalentTo(["store-first"]);

        var text = await store.CountProductsAsync(Query(text: "second", limit: 24), default);
        text.Should().Be(1);

        // The fixture database is shared, so the paging check is scoped to this test's category.
        var page = await store.ListProductsAsync(
            Query(sort: "newest", limit: 1, categoryIds: [category.Id]), default);
        page.HasMore.Should().BeTrue();
        page.Items.Single().Product.Slug.Should().Be("store-second");

        var next = await store.ListProductsAsync(Query(
            sort: "newest",
            limit: 1,
            categoryIds: [category.Id],
            cursor: new CatalogCursorPosition(
                "newest",
                SouqSmart.Application.Features.Catalog.CatalogMapping.SortKeyOf(page.Items[0], "newest"),
                page.Items[0].Product.Id)), default);

        next.Items.Single().Product.Slug.Should().Be("store-first");
        next.HasMore.Should().BeFalse();
    }

    private static CatalogQuery Query(
        string? text = null,
        IReadOnlyCollection<AttributePredicate>? attributes = null,
        string sort = "newest",
        int limit = 24,
        CatalogCursorPosition? cursor = null,
        IReadOnlyCollection<Guid>? categoryIds = null) =>
        new(text, categoryIds ?? [], [], null, attributes ?? [], sort, cursor, limit);

    private static async Task<Product> SeedPublishedProductAsync(
        SouqSmartDbContext db,
        string slug,
        bool withImage = true)
    {
        var category = await db.Categories.FirstOrDefaultAsync(candidate => candidate.Slug == "constraint-category")
            ?? Category.Create(null, "constraint-category", "تصنيف", "Constraint category", null, null, null, 0, Now);

        if (db.Entry(category).State == EntityState.Detached)
        {
            db.Categories.Add(category);
        }

        var product = Product.Create(slug, $"{slug} عربي", slug, "short", "short", "full", "full",
            null, category.Id, null, Now);

        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);

        db.Products.Add(product);

        if (withImage)
        {
            db.ProductMedia.Add(Media(product.Id, await SeedFileAssetAsync(db), primary: true));
        }

        return product;
    }

    /// <summary>`product_media.file_asset_id` is a real foreign key, so each media row needs an asset.</summary>
    private static async Task<Guid> SeedFileAssetAsync(SouqSmartDbContext db)
    {
        var user = UserAccount.Register(
            $"catalog.media.{Guid.NewGuid():N}@example.com", "pbkdf2-sha256$1$AA==$AA==",
            "Catalog", "Media", AccountType.Individual, "en", Now);

        db.UserAccounts.Add(user);

        var asset = FileAsset.Declare(user.Id, "ProductImage", "image.jpg", "image/jpeg", 1024, Now);
        db.FileAssets.Add(asset);

        await db.SaveChangesAsync();

        return asset.Id;
    }

    private static ProductVariant Variant(Guid productId, string sku) =>
        ProductVariant.Create(productId, sku, "نسخة", sku, null, new Dictionary<string, string>(),
            null, null, null, null, true, Now);

    private static ProductMedia Media(Guid productId, Guid fileAssetId, bool primary) =>
        ProductMedia.Create(productId, fileAssetId, ProductMediaType.Image, 0, null, null, primary, Now);
}
