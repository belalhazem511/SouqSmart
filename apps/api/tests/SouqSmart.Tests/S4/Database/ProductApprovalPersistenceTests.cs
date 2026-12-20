using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Persistence.Stores;
using SouqSmart.Tests.S1.Database;

namespace SouqSmart.Tests.S4.Database;

/// <summary>
/// Found by the S11 real-API smoke: the admin product approval marked the review Approved but the
/// product stayed Draft in PostgreSQL, because <c>FindProductRowAsync</c> loaded the product
/// <c>AsNoTracking</c> and the handler mutates that row (<c>ApplySharedFields</c>, <c>Publish</c>)
/// before <c>SaveChangesAsync</c>. The row the store returns for a write path must be tracked.
/// </summary>
[Collection(PostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class ProductApprovalPersistenceTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_product_row_mutated_through_the_governance_store_persists_publication()
    {
        var tag = Guid.NewGuid().ToString("N");
        Guid productId;
        await using (var db = fixture.CreateContext())
        {
            var companyType = CompanyType.Create(Guid.NewGuid(), $"s4-type-{tag}"[..20], "بائع", "Seller");
            db.CompanyTypes.Add(companyType);
            var company = Company.CreateDraft($"s4-co-{tag}"[..24], "بائع", $"Seller {tag[..8]}", "بائع", $"Seller {tag[..8]}",
                companyType.Id, $"s4-co-{tag}@example.com", "+201000000001", null, null, Now);
            db.Companies.Add(company);
            var category = Category.Create(null, $"s4-cat-{tag}"[..30], "تصنيف", "Category", null, null, null, 0, Now);
            db.Categories.Add(category);
            var product = Product.Create($"s4-prod-{tag}"[..40], "منتج", $"Product {tag[..8]}", "وصف", "Short", "وصف كامل", "Full description",
                null, category.Id, company.Id, Now);
            db.Products.Add(product);
            await db.SaveChangesAsync();
            productId = product.Id;
        }

        // The approval handler path: load the row, apply shared fields, publish, save.
        await using (var db = fixture.CreateContext())
        {
            var store = new CatalogGovernanceStore(db);
            var row = await store.FindProductRowAsync(productId, CancellationToken.None);
            row.Should().NotBeNull();
            row!.Product.ApplySharedFields("منتج", $"Product {tag[..8]}", "وصف", "Short", "وصف كامل", "Full description",
                null, row.Product.CategoryId, Now);
            row.Product.Publish(hasActiveVariant: true, hasPrimaryImage: true, Now);
            await store.SaveChangesAsync(CancellationToken.None);
        }

        await using (var db = fixture.CreateContext())
        {
            var stored = await db.Products.AsNoTracking().SingleAsync(product => product.Id == productId);
            stored.Status.Should().Be(ProductStatus.Published, "the approval must persist the publication, not only the review status");
            stored.PublishedAt.Should().NotBeNull();
        }
    }
}
