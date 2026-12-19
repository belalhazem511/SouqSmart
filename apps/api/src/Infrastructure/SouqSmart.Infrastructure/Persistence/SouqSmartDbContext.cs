using Attribute = SouqSmart.Domain.Entities.Attribute;
using Microsoft.EntityFrameworkCore;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence;

public class SouqSmartDbContext(DbContextOptions<SouqSmartDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<VerificationToken> VerificationTokens => Set<VerificationToken>();

    public DbSet<CustomerProfile> CustomerProfiles => Set<CustomerProfile>();

    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();

    public DbSet<Address> Addresses => Set<Address>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<FileAsset> FileAssets => Set<FileAsset>();

    public DbSet<TwoFactorRecoveryCode> TwoFactorRecoveryCodes => Set<TwoFactorRecoveryCode>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<CompanyType> CompanyTypes => Set<CompanyType>();

    public DbSet<CompanyMembership> CompanyMemberships => Set<CompanyMembership>();

    public DbSet<CompanyDocument> CompanyDocuments => Set<CompanyDocument>();

    public DbSet<CompanyBadge> CompanyBadges => Set<CompanyBadge>();

    public DbSet<ServiceArea> ServiceAreas => Set<ServiceArea>();

    public DbSet<CompanyApprovalReview> CompanyApprovalReviews => Set<CompanyApprovalReview>();

    // S3 — Catalog core.
    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();

    public DbSet<ProductMedia> ProductMedia => Set<ProductMedia>();

    public DbSet<Brand> Brands => Set<Brand>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Attribute> Attributes => Set<Attribute>();

    public DbSet<CategoryAttribute> CategoryAttributes => Set<CategoryAttribute>();

    public DbSet<AttributeValue> AttributeValues => Set<AttributeValue>();

    // S4 — Catalog governance.
    public DbSet<ProductReviewRequest> ProductReviewRequests => Set<ProductReviewRequest>();

    public DbSet<BrandRequest> BrandRequests => Set<BrandRequest>();

    public DbSet<CategoryRequest> CategoryRequests => Set<CategoryRequest>();

    public DbSet<ProductImportJob> ProductImportJobs => Set<ProductImportJob>();

    public DbSet<CompatibilityRule> CompatibilityRules => Set<CompatibilityRule>();

    public DbSet<ProductCompatibility> ProductCompatibilities => Set<ProductCompatibility>();

    public DbSet<SellerOffer> SellerOffers => Set<SellerOffer>();

    public DbSet<Inventory> Inventories => Set<Inventory>();

    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    public DbSet<InventoryReservation> InventoryReservations => Set<InventoryReservation>();

    public DbSet<StockAlert> StockAlerts => Set<StockAlert>();

    public DbSet<CommissionRule> CommissionRules => Set<CommissionRule>();

    // S6 — Shopping.
    public DbSet<Cart> Carts => Set<Cart>();

    // S7 — Orders, payments and fulfilment.
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<VendorOrder> VendorOrders => Set<VendorOrder>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<PaymentGroup> PaymentGroups => Set<PaymentGroup>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShippingRate> ShippingRates => Set<ShippingRate>();
    public DbSet<FinancialTransaction> FinancialTransactions => Set<FinancialTransaction>();
    public DbSet<Settlement> Settlements => Set<Settlement>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<Invoice> Invoices => Set<Invoice>();

    // S9 — Quotations.
    public DbSet<PropertyType> PropertyTypes => Set<PropertyType>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<QuotationRequest> QuotationRequests => Set<QuotationRequest>();
    public DbSet<QuotationRoom> QuotationRooms => Set<QuotationRoom>();
    public DbSet<QuotationItem> QuotationItems => Set<QuotationItem>();
    public DbSet<QuotationRecipient> QuotationRecipients => Set<QuotationRecipient>();
    public DbSet<QuotationOffer> QuotationOffers => Set<QuotationOffer>();
    public DbSet<QuotationOfferItem> QuotationOfferItems => Set<QuotationOfferItem>();

    // S10 — installation and consultation.
    public DbSet<ServiceProvider> ServiceProviders => Set<ServiceProvider>();
    public DbSet<InstallationRequest> InstallationRequests => Set<InstallationRequest>();
    public DbSet<InstallationAppointment> InstallationAppointments => Set<InstallationAppointment>();
    public DbSet<ConsultationRequest> ConsultationRequests => Set<ConsultationRequest>();

    // S11 — after-sales, reviews and support.
    public DbSet<ReturnRequest> ReturnRequests => Set<ReturnRequest>();
    public DbSet<ReturnItem> ReturnItems => Set<ReturnItem>();
    public DbSet<Warranty> Warranties => Set<Warranty>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();

    public DbSet<CartItem> CartItems => Set<CartItem>();

    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();

    public DbSet<Coupon> Coupons => Set<Coupon>();

    public DbSet<CouponUsage> CouponUsages => Set<CouponUsage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SouqSmartDbContext).Assembly);

        // SQL functions owned by the CatalogCore migration: attribute filters compare numbers as
        // numbers (never text), and the keyset tiebreak uses the database's own uuid order.
        modelBuilder.HasDbFunction(typeof(CatalogFunctions).GetMethod(nameof(CatalogFunctions.AttributeNumber))!)
            .HasName("catalog_attribute_numeric")
            .IsBuiltIn(false);

        modelBuilder.HasDbFunction(typeof(CatalogFunctions).GetMethod(nameof(CatalogFunctions.AttributeText))!)
            .HasName("catalog_attribute_text")
            .IsBuiltIn(false);

        modelBuilder.HasDbFunction(typeof(CatalogFunctions).GetMethod(nameof(CatalogFunctions.CategoryVisible))!)
            .HasName("catalog_category_visible")
            .IsBuiltIn(false);

        modelBuilder.HasDbFunction(typeof(CatalogFunctions).GetMethod(nameof(CatalogFunctions.UuidAfter))!)
            .HasName("catalog_uuid_after")
            .IsBuiltIn(false);

        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// A unique violation becomes the documented business error (G-10) instead of a
    /// raw 500. Every other database failure keeps its original type.
    /// </summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            var mapped = UniqueViolationMapper.Map(exception);

            if (mapped is null)
            {
                throw;
            }

            throw mapped;
        }
    }
}

