using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Infrastructure.Persistence.Configurations;

public sealed class ReturnRequestConfiguration : IEntityTypeConfiguration<ReturnRequest>
{
    public void Configure(EntityTypeBuilder<ReturnRequest> builder)
    {
        builder.ToTable("return_requests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ReturnNumber).HasColumnName("return_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.VendorOrderId).HasColumnName("vendor_order_id");
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Reason).HasColumnName("reason").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasMaxLength(1000);
        builder.Property(x => x.EvidenceFileIds).HasColumnName("evidence_file_ids").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.PreferredResolution).HasColumnName("preferred_resolution").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.PickupAddressId).HasColumnName("pickup_address_id");
        builder.Property(x => x.RefundAmount).HasColumnName("refund_amount").HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(x => x.RefundId).HasColumnName("refund_id");
        builder.Property(x => x.RequestedAt).HasColumnName("requested_at");
        builder.Property(x => x.ApprovedAt).HasColumnName("approved_at");
        builder.Property(x => x.ReceivedAt).HasColumnName("received_at");
        builder.Property(x => x.ResolvedAt).HasColumnName("resolved_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.ReturnNumber).IsUnique().HasDatabaseName("ux_return_requests_number");
        builder.HasIndex(x => x.OrderId).HasDatabaseName("ix_return_requests_order_id");
        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAt }).HasDatabaseName("ix_return_requests_customer_created");
        builder.HasIndex(x => x.Status).HasDatabaseName("ix_return_requests_status");
        builder.ToTable(table => table.HasCheckConstraint("ck_return_requests_refund", "refund_amount >= 0"));

        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<VendorOrder>().WithMany().HasForeignKey(x => x.VendorOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Address>().WithMany().HasForeignKey(x => x.PickupAddressId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Refund>().WithMany().HasForeignKey(x => x.RefundId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReturnItemConfiguration : IEntityTypeConfiguration<ReturnItem>
{
    public void Configure(EntityTypeBuilder<ReturnItem> builder)
    {
        builder.ToTable("return_items");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ReturnRequestId).HasColumnName("return_request_id");
        builder.Property(x => x.OrderItemId).HasColumnName("order_item_id");
        builder.Property(x => x.Quantity).HasColumnName("quantity");
        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        builder.Property(x => x.Condition).HasColumnName("condition").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.RefundAmount).HasColumnName("refund_amount").HasPrecision(18, 2).HasDefaultValue(0m);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => new { x.ReturnRequestId, x.OrderItemId }).IsUnique()
            .HasDatabaseName("ux_return_items_request_item");
        builder.HasIndex(x => x.OrderItemId).HasDatabaseName("ix_return_items_order_item");
        builder.ToTable(table => table.HasCheckConstraint("ck_return_items_quantity", "quantity > 0 AND refund_amount >= 0"));

        builder.HasOne<ReturnRequest>().WithMany().HasForeignKey(x => x.ReturnRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrderItem>().WithMany().HasForeignKey(x => x.OrderItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WarrantyConfiguration : IEntityTypeConfiguration<Warranty>
{
    public void Configure(EntityTypeBuilder<Warranty> builder)
    {
        builder.ToTable("warranties");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.OrderItemId).HasColumnName("order_item_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.StartDate).HasColumnName("start_date");
        builder.Property(x => x.EndDate).HasColumnName("end_date");
        builder.Property(x => x.DurationMonths).HasColumnName("duration_months");
        builder.Property(x => x.Provider).HasColumnName("provider").HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.TermsAr).HasColumnName("terms_ar").HasMaxLength(2000);
        builder.Property(x => x.TermsEn).HasColumnName("terms_en").HasMaxLength(2000);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ClaimedAt).HasColumnName("claimed_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => new { x.OrderItemId, x.CompanyId }).IsUnique().HasDatabaseName("ux_warranties_item_company");
        builder.HasIndex(x => new { x.CompanyId, x.Status, x.EndDate }).HasDatabaseName("ix_warranties_company_status_end");
        builder.ToTable(table => table.HasCheckConstraint("ck_warranties_dates", "end_date >= start_date AND duration_months >= 0"));

        builder.HasOne<OrderItem>().WithMany().HasForeignKey(x => x.OrderItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("reviews");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ProductId).HasColumnName("product_id");
        builder.Property(x => x.ProductVariantId).HasColumnName("product_variant_id");
        builder.Property(x => x.OrderItemId).HasColumnName("order_item_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.Rating).HasColumnName("rating");
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(200);
        builder.Property(x => x.Body).HasColumnName("body").HasMaxLength(4000);
        builder.Property(x => x.MediaFileIds).HasColumnName("media_file_ids").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.VendorReply).HasColumnName("vendor_reply").HasMaxLength(4000);
        builder.Property(x => x.VendorRepliedAt).HasColumnName("vendor_replied_at");
        builder.Property(x => x.PublishedAt).HasColumnName("published_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        builder.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();

        builder.HasIndex(x => x.OrderItemId).IsUnique().HasFilter("order_item_id IS NOT NULL")
            .HasDatabaseName("ux_reviews_order_item");
        builder.HasIndex(x => new { x.ProductId, x.Status, x.PublishedAt }).HasDatabaseName("ix_reviews_product_status_published");
        builder.HasIndex(x => x.CustomerUserId).HasDatabaseName("ix_reviews_customer");
        builder.HasIndex(x => x.CompanyId).HasDatabaseName("ix_reviews_company");
        builder.ToTable(table => table.HasCheckConstraint("ck_reviews_rating", "rating >= 1 AND rating <= 5"));

        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(x => x.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrderItem>().WithMany().HasForeignKey(x => x.OrderItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.ToTable("support_tickets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.TicketNumber).HasColumnName("ticket_number").HasMaxLength(32).IsRequired();
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.CompanyId).HasColumnName("company_id");
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.Subject).HasColumnName("subject").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Category).HasColumnName("category").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Priority).HasColumnName("priority").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.AssignedToUserId).HasColumnName("assigned_to_user_id");
        builder.Property(x => x.ClosedAt).HasColumnName("closed_at");
        builder.Property(x => x.LastMessageAt).HasColumnName("last_message_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        builder.HasIndex(x => x.TicketNumber).IsUnique().HasDatabaseName("ux_support_tickets_number");
        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAt }).HasDatabaseName("ix_support_tickets_customer_created");
        builder.HasIndex(x => new { x.Status, x.Priority }).HasDatabaseName("ix_support_tickets_status_priority");
        builder.HasIndex(x => new { x.AssignedToUserId, x.Status }).HasDatabaseName("ix_support_tickets_assigned_status");
        builder.HasIndex(x => x.LastMessageAt).HasDatabaseName("ix_support_tickets_last_message");

        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("conversations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SupportTicketId).HasColumnName("support_ticket_id");
        builder.Property(x => x.OrderId).HasColumnName("order_id");
        builder.Property(x => x.QuotationRequestId).HasColumnName("quotation_request_id");
        builder.Property(x => x.CustomerUserId).HasColumnName("customer_user_id");
        builder.Property(x => x.CounterpartyCompanyId).HasColumnName("counterparty_company_id");
        builder.Property(x => x.CounterpartyUserId).HasColumnName("counterparty_user_id");
        builder.Property(x => x.Subject).HasColumnName("subject").HasMaxLength(200);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.LastMessageAt).HasColumnName("last_message_at");
        builder.Property(x => x.LastMessagePreview).HasColumnName("last_message_preview").HasMaxLength(200);
        builder.Property(x => x.CustomerUnreadCount).HasColumnName("customer_unread_count").HasDefaultValue(0);
        builder.Property(x => x.CounterpartyUnreadCount).HasColumnName("counterparty_unread_count").HasDefaultValue(0);
        builder.Property(x => x.StaffUnreadCount).HasColumnName("staff_unread_count").HasDefaultValue(0);
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        builder.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();

        builder.HasIndex(x => x.SupportTicketId).HasDatabaseName("ix_conversations_support_ticket");
        builder.HasIndex(x => new { x.CustomerUserId, x.LastMessageAt }).HasDatabaseName("ix_conversations_customer_last");
        builder.HasIndex(x => new { x.CounterpartyCompanyId, x.LastMessageAt }).HasDatabaseName("ix_conversations_company_last");
        builder.HasIndex(x => new { x.Type, x.CustomerUserId, x.OrderId, x.QuotationRequestId }).HasDatabaseName("ix_conversations_context");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_conversations_unread",
            "customer_unread_count >= 0 AND counterparty_unread_count >= 0 AND staff_unread_count >= 0"));

        builder.HasOne<SupportTicket>().WithMany().HasForeignKey(x => x.SupportTicketId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<QuotationRequest>().WithMany().HasForeignKey(x => x.QuotationRequestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(x => x.CounterpartyCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CounterpartyUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("messages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.ConversationId).HasColumnName("conversation_id");
        builder.Property(x => x.SenderUserId).HasColumnName("sender_user_id");
        builder.Property(x => x.Body).HasColumnName("body").HasMaxLength(5000).IsRequired();
        builder.Property(x => x.AttachmentFileIds).HasColumnName("attachment_file_ids").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.IsInternal).HasColumnName("is_internal").HasDefaultValue(false);
        builder.Property(x => x.ClientKey).HasColumnName("client_key").HasMaxLength(100);
        builder.Property(x => x.RequestHash).HasColumnName("request_hash").HasMaxLength(64);
        builder.Property(x => x.ReadAt).HasColumnName("read_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => new { x.ConversationId, x.CreatedAt }).HasDatabaseName("ix_messages_conversation_created");
        builder.HasIndex(x => x.ConversationId).HasDatabaseName("ix_messages_conversation");
        builder.HasIndex(x => new { x.ConversationId, x.SenderUserId, x.ClientKey }).IsUnique().HasFilter("client_key IS NOT NULL")
            .HasDatabaseName("ux_messages_sender_client_key");
        builder.ToTable(table => table.HasCheckConstraint("ck_messages_body", "length(btrim(body)) > 0"));

        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.SenderUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
