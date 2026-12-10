using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OffersInventoryAndReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "commission_rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    rate = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_commission_rules", x => x.id);
                    table.CheckConstraint("ck_commission_rules_rate", "rate >= 0 AND rate <= 1");
                });

            migrationBuilder.CreateTable(
                name: "seller_offers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "EGP"),
                    compare_at_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    min_order_quantity = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    max_order_quantity = table.Column<int>(type: "integer", nullable: true),
                    lead_time_days = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    lead_time_max_days = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    commission_rule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_seller_offers", x => x.id);
                    table.CheckConstraint("ck_seller_offers_price", "price > 0 AND min_order_quantity >= 1 AND (compare_at_price IS NULL OR compare_at_price > price) AND (max_order_quantity IS NULL OR max_order_quantity >= min_order_quantity)");
                    table.ForeignKey(
                        name: "FK_seller_offers_commission_rules_commission_rule_id",
                        column: x => x.commission_rule_id,
                        principalTable: "commission_rules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_seller_offers_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_seller_offers_product_variants_product_variant_id",
                        column: x => x.product_variant_id,
                        principalTable: "product_variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_seller_offers_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inventories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    seller_offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity_on_hand = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    quantity_reserved = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    low_stock_threshold = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    last_counted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventories", x => x.id);
                    table.CheckConstraint("ck_inventories_quantities", "quantity_on_hand >= 0 AND quantity_reserved >= 0 AND quantity_reserved <= quantity_on_hand AND low_stock_threshold >= 0");
                    table.ForeignKey(
                        name: "FK_inventories_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventories_product_variants_product_variant_id",
                        column: x => x.product_variant_id,
                        principalTable: "product_variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventories_seller_offers_seller_offer_id",
                        column: x => x.seller_offer_id,
                        principalTable: "seller_offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_alerts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    seller_offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_alerts", x => x.id);
                    table.CheckConstraint("ck_stock_alerts_one_contact", "(user_account_id IS NULL) <> (email IS NULL)");
                    table.ForeignKey(
                        name: "FK_stock_alerts_seller_offers_seller_offer_id",
                        column: x => x.seller_offer_id,
                        principalTable: "seller_offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_alerts_user_accounts_user_account_id",
                        column: x => x.user_account_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inventory_reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    inventory_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seller_offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    settled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_reservations", x => x.id);
                    table.CheckConstraint("ck_inventory_reservations_quantity", "quantity > 0");
                    table.ForeignKey(
                        name: "FK_inventory_reservations_inventories_inventory_id",
                        column: x => x.inventory_id,
                        principalTable: "inventories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_reservations_seller_offers_seller_offer_id",
                        column: x => x.seller_offer_id,
                        principalTable: "seller_offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inventory_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    inventory_id = table.Column<Guid>(type: "uuid", nullable: false),
                    seller_offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity_delta = table.Column<int>(type: "integer", nullable: false),
                    quantity_after = table.Column<int>(type: "integer", nullable: false),
                    reference_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    reference_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_transactions", x => x.id);
                    table.ForeignKey(
                        name: "FK_inventory_transactions_inventories_inventory_id",
                        column: x => x.inventory_id,
                        principalTable: "inventories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_transactions_seller_offers_seller_offer_id",
                        column: x => x.seller_offer_id,
                        principalTable: "seller_offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_transactions_user_accounts_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_commission_rules_status",
                table: "commission_rules",
                columns: new[] { "status", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "ux_commission_rules_code",
                table: "commission_rules",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inventories_company",
                table: "inventories",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventories_product_variant_id",
                table: "inventories",
                column: "product_variant_id");

            migrationBuilder.CreateIndex(
                name: "ux_inventories_offer",
                table: "inventories",
                column: "seller_offer_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inventory_reservations_expires_active",
                table: "inventory_reservations",
                column: "expires_at",
                filter: "status = 'Active'");

            migrationBuilder.CreateIndex(
                name: "ix_inventory_reservations_inventory_status",
                table: "inventory_reservations",
                columns: new[] { "inventory_id", "status", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_reservations_seller_offer_id",
                table: "inventory_reservations",
                column: "seller_offer_id");

            migrationBuilder.CreateIndex(
                name: "ux_inventory_reservations_idempotency",
                table: "inventory_reservations",
                column: "idempotency_key",
                unique: true,
                filter: "idempotency_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_actor_user_id",
                table: "inventory_transactions",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_inventory_transactions_inventory",
                table: "inventory_transactions",
                columns: new[] { "inventory_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_inventory_transactions_offer",
                table: "inventory_transactions",
                columns: new[] { "seller_offer_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_inventory_transactions_reference",
                table: "inventory_transactions",
                columns: new[] { "reference_type", "reference_id" });

            migrationBuilder.CreateIndex(
                name: "IX_seller_offers_commission_rule_id",
                table: "seller_offers",
                column: "commission_rule_id");

            migrationBuilder.CreateIndex(
                name: "ix_seller_offers_company_status",
                table: "seller_offers",
                columns: new[] { "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_seller_offers_product_status",
                table: "seller_offers",
                columns: new[] { "product_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_seller_offers_status_price",
                table: "seller_offers",
                columns: new[] { "status", "price" });

            migrationBuilder.CreateIndex(
                name: "ix_seller_offers_variant_status",
                table: "seller_offers",
                columns: new[] { "product_variant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_seller_offers_variant_company",
                table: "seller_offers",
                columns: new[] { "product_variant_id", "company_id" },
                unique: true,
                filter: "archived_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_stock_alerts_offer_status",
                table: "stock_alerts",
                columns: new[] { "seller_offer_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_alerts_user_account_id",
                table: "stock_alerts",
                column: "user_account_id");

            migrationBuilder.CreateIndex(
                name: "ux_stock_alerts_offer_email",
                table: "stock_alerts",
                columns: new[] { "seller_offer_id", "email" },
                unique: true,
                filter: "email IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_stock_alerts_offer_user",
                table: "stock_alerts",
                columns: new[] { "seller_offer_id", "user_account_id" },
                unique: true,
                filter: "user_account_id IS NOT NULL");

            // RLS convention (migration EnableRowLevelSecurity): a new table is never left open.
            migrationBuilder.Sql("""
                ALTER TABLE seller_offers ENABLE ROW LEVEL SECURITY;
                ALTER TABLE inventories ENABLE ROW LEVEL SECURITY;
                ALTER TABLE inventory_transactions ENABLE ROW LEVEL SECURITY;
                ALTER TABLE inventory_reservations ENABLE ROW LEVEL SECURITY;
                ALTER TABLE stock_alerts ENABLE ROW LEVEL SECURITY;
                ALTER TABLE commission_rules ENABLE ROW LEVEL SECURITY;
                """);

            // INV-17: the ledger is append-only. A raw UPDATE or DELETE fails in the database,
            // not only in the domain.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION inventory_transactions_append_only()
                RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'inventory_transactions is an append-only ledger';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_inventory_transactions_append_only
                    BEFORE UPDATE OR DELETE ON inventory_transactions
                    FOR EACH ROW EXECUTE FUNCTION inventory_transactions_append_only();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_inventory_transactions_append_only ON inventory_transactions;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS inventory_transactions_append_only();");

            migrationBuilder.DropTable(
                name: "inventory_reservations");

            migrationBuilder.DropTable(
                name: "inventory_transactions");

            migrationBuilder.DropTable(
                name: "stock_alerts");

            migrationBuilder.DropTable(
                name: "inventories");

            migrationBuilder.DropTable(
                name: "seller_offers");

            migrationBuilder.DropTable(
                name: "commission_rules");
        }
    }
}
