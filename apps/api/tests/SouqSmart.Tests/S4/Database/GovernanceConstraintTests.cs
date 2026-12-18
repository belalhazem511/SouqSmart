using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S4.Database;

/// <summary>
/// The S4 constraints that only PostgreSQL can prove: the revision unique, the pending-name
/// partial uniques, the INV-18 publish guard, the self-pair checks and the non-negative counts.
/// The fixture database is shared, so every assertion is scoped to this test's own rows.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class GovernanceConstraintTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_s4_migration_created_the_six_governance_tables()
    {
        await using var db = fixture.CreateContext();

        var tables = await db.Database
            .SqlQuery<string>($"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
            .ToListAsync();

        tables.Should().Contain(
        [
            "product_review_requests",
            "brand_requests",
            "category_requests",
            "product_import_jobs",
            "compatibility_rules",
            "product_compatibility",
        ]);

        var applied = await db.Database
            .SqlQuery<string>($"SELECT \"MigrationId\" AS \"Value\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"")
            .ToListAsync();

        // One per slice: S1 (two), S2, S3, S4, the RLS hardening, S5, S6, S7 (two), S8, S9, the function-privilege hardening and S10.
        applied.Should().HaveCount(14);
        applied[^1].Should().EndWith("InstallationAndConsultation");
    }

    [Fact]
    public async Task A_product_cannot_have_two_reviews_with_the_same_revision()
    {
        await using var db = fixture.CreateContext();
        var (product, user, company) = await SeedProductAsync(db, "review-revision");

        db.ProductReviewRequests.Add(ProductReviewRequest.Submit(
            product.Id, user.Id, company.Id, 1, "{}", new string('a', 64), Now));
        await db.SaveChangesAsync();

        db.ProductReviewRequests.Add(ProductReviewRequest.Submit(
            product.Id, user.Id, company.Id, 1, "{}", new string('b', 64), Now));

        // The mapper turns the unique violation into the contract's code, never a 500.
        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task Two_pending_brand_requests_with_the_same_name_are_refused()
    {
        await using var db = fixture.CreateContext();
        var (_, _, company) = await SeedProductAsync(db, "brand-pending");
        var name = $"pending-{Guid.NewGuid():N}"[..30];

        db.BrandRequests.Add(BrandRequest.Submit(company.Id, "علامة", name, null, null, null, Now));
        await db.SaveChangesAsync();

        db.BrandRequests.Add(BrandRequest.Submit(company.Id, "علامة", name.ToUpperInvariant(), null, null, null, Now));

        var act = async () => await db.SaveChangesAsync();

        (await act.Should().ThrowAsync<BusinessRuleException>())
            .Which.Code.Should().Be(ErrorCodes.DuplicateBrand);
    }

    [Fact]
    public async Task A_published_rule_without_evidence_is_refused_by_the_database()
    {
        await using var db = fixture.CreateContext();
        var (source, _, _) = await SeedProductAsync(db, "rule-source");
        var (target, _, _) = await SeedProductAsync(db, "rule-target");

        var act = async () => await db.Database.ExecuteSqlAsync($"""
            INSERT INTO compatibility_rules (id, source_product_id, target_product_id, result,
                evidence_type, evidence_reference, effective_from, status, created_at)
            VALUES ({Guid.NewGuid()}, {source.Id}, {target.Id}, 'Compatible',
                'ManufacturerSpec', '', now(), 'Published', now())
            """);

        var error = await act.Should().ThrowAsync<PostgresException>();

        error.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        error.Which.ConstraintName.Should().Be("ck_compatibility_rules_published_evidence");
    }

    [Fact]
    public async Task A_rule_against_itself_is_refused_by_the_database()
    {
        await using var db = fixture.CreateContext();
        var (product, _, _) = await SeedProductAsync(db, "self-pair");

        var act = async () => await db.Database.ExecuteSqlAsync($"""
            INSERT INTO compatibility_rules (id, source_product_id, target_product_id, result,
                evidence_type, evidence_reference, effective_from, status, created_at)
            VALUES ({Guid.NewGuid()}, {product.Id}, {product.Id}, 'Compatible',
                'ManufacturerSpec', 'REF', now(), 'Draft', now())
            """);

        (await act.Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be("ck_compatibility_rules_distinct");
    }

    [Fact]
    public async Task An_import_job_cannot_store_negative_counts()
    {
        await using var db = fixture.CreateContext();
        var (_, user, company) = await SeedProductAsync(db, "job-counts");
        var asset = FileAsset.Declare(user.Id, "ProductImport", "rows.csv", "text/csv", 128, Now);
        db.FileAssets.Add(asset);
        await db.SaveChangesAsync();

        var act = async () => await db.Database.ExecuteSqlAsync($$"""
            INSERT INTO product_import_jobs (id, company_id, uploaded_by_user_id, file_asset_id,
                format, status, total_rows, valid_rows, error_rows, applied_rows, failed_rows,
                validation_summary, expires_at, created_at)
            VALUES ({{Guid.NewGuid()}}, {{company.Id}}, {{user.Id}}, {{asset.Id}},
                'Csv', 'Uploaded', -1, 0, 0, 0, 0, '{}'::jsonb, now(), now())
            """);

        (await act.Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be("ck_product_import_jobs_counts");
    }

    [Fact]
    public async Task A_compatibility_projection_cannot_point_at_itself()
    {
        await using var db = fixture.CreateContext();
        var (product, _, _) = await SeedProductAsync(db, "projection");

        var act = async () => await db.Database.ExecuteSqlAsync($"""
            INSERT INTO product_compatibility (id, product_id, compatible_with_product_id, result, created_at)
            VALUES ({Guid.NewGuid()}, {product.Id}, {product.Id}, 'Compatible', now())
            """);

        (await act.Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be("ck_product_compatibility_distinct");
    }

    private static async Task<(Product Product, UserAccount User, Company Company)> SeedProductAsync(
        SouqSmartDbContext db,
        string slug)
    {
        var type = await db.CompanyTypes.FirstAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var user = UserAccount.Register(
            $"governance.{suffix}@example.com",
            "pbkdf2-sha256$1$AA==$AA==",
            "Governance",
            slug,
            AccountType.Individual,
            "en",
            Now);

        db.UserAccounts.Add(user);

        var company = Company.CreateDraft(
            $"gov-{slug}-{suffix}"[..Math.Min(50, 4 + slug.Length + 8)],
            "شركة",
            $"Governance {slug}",
            "شركة",
            $"Governance {slug}",
            type.Id,
            $"company.{suffix}@example.com",
            "+201000000000",
            null,
            null,
            Now);

        db.Companies.Add(company);

        var category = await db.Categories.FirstOrDefaultAsync(candidate => candidate.Slug == "constraint-category")
            ?? Category.Create(null, "constraint-category", "تصنيف", "Constraint category", null, null, null, 0, Now);

        if (db.Entry(category).State == EntityState.Detached)
        {
            db.Categories.Add(category);
        }

        var product = Product.Create(
            $"gov-{slug}-{suffix}"[..Math.Min(60, 4 + slug.Length + 8)],
            "منتج",
            $"Governance {slug}",
            "short",
            "short",
            "full",
            "full",
            null,
            category.Id,
            company.Id,
            Now);

        product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
        db.Products.Add(product);

        await db.SaveChangesAsync();

        return (product, user, company);
    }
}
