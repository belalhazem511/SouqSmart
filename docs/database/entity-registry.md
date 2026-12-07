# Candidate entity registry v0.1

Transcribed from the original technical reference. Not a final database schema; fields, constraints and relationships require review before migrations.

| Module | Candidate entities |
| --- | --- |
| Authentication | UserAccount, Role, UserRole, Session, VerificationToken |
| Customers | CustomerProfile, BusinessProfile, Address |
| Companies | Company, CompanyType, CompanyDocument, CompanyBadge, ServiceArea |
| Catalog | Product, ProductVariant, Brand, Category, ProductMedia |
| Specifications | Attribute, CategoryAttribute, AttributeValue |
| Compatibility | CompatibilityRule, ProductCompatibility |
| Sales | SellerOffer, Inventory, InventoryTransaction |
| Shopping | Cart, CartItem, WishlistItem |
| Orders | Order, VendorOrder, OrderItem, OrderStatusHistory |
| Quotations | QuotationRequest, PropertyType, RoomType, QuotationRoom, QuotationItem, QuotationRecipient, QuotationOffer, QuotationOfferItem |
| Finance | Payment, PaymentGroup, CommissionRule, FinancialTransaction, Settlement, Refund, Invoice |
| Shipping | Shipment, ShippingRate |
| Installation | ServiceProvider, InstallationRequest, InstallationAppointment |
| Consultation | ConsultationRequest |
| Marketing | Promotion, Coupon, CouponUsage, AdvertisingCampaign |
| Subscriptions | SubscriptionPlan, CompanySubscription |
| After-sales | ReturnRequest, ReturnItem, Warranty |
| Support | Review, SupportTicket, Conversation, Message |
| Management | Notification, ContentSection, SystemSetting, AuditLog |
| Approvals | CompanyReview, ProductReviewRequest, BrandRequest |

## Core relationships
- UserAccount → roles; vendor can use buyer mode under one identity.
- Product → ProductVariant → SellerOffer → Inventory.
- Order → VendorOrder → OrderItem; snapshot commercial data.
- QuotationRequest → QuotationRoom → QuotationItem; recipients and versioned offers; one accepted offer per request.
- Payment groups, refunds, ledger and settlements must be auditable.
- Use relational constraints and transactions; do not write another module's records directly.
