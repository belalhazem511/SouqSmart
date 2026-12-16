using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Quotations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "seller_offer_id",
                table: "order_items",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "product_variant_id",
                table: "order_items",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "product_id",
                table: "order_items",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.CreateTable(
                name: "property_types",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_property_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "room_types",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "quotation_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_variant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    preferred_brand_id = table.Column<Guid>(type: "uuid", nullable: true),
                    description_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    description_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_items", x => x.id);
                    table.CheckConstraint("ck_quotation_items_quantity", "quantity >= 1");
                    table.CheckConstraint("ck_quotation_items_subject", "product_variant_id IS NOT NULL OR category_id IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_quotation_items_brands_preferred_brand_id",
                        column: x => x.preferred_brand_id,
                        principalTable: "brands",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quotation_items_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quotation_items_product_variants_product_variant_id",
                        column: x => x.product_variant_id,
                        principalTable: "product_variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "quotation_offer_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    product_variant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    description_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    description_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    line_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    warranty_months = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_offer_items", x => x.id);
                    table.CheckConstraint("ck_quotation_offer_items_price", "unit_price >= 0");
                    table.CheckConstraint("ck_quotation_offer_items_quantity", "quantity > 0");
                    table.ForeignKey(
                        name: "FK_quotation_offer_items_product_variants_product_variant_id",
                        column: x => x.product_variant_id,
                        principalTable: "product_variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quotation_offer_items_quotation_items_quotation_item_id",
                        column: x => x.quotation_item_id,
                        principalTable: "quotation_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "quotation_offers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    discount_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    tax_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    shipping_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "EGP"),
                    valid_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    terms_ar = table.Column<string>(type: "text", nullable: true),
                    terms_en = table.Column<string>(type: "text", nullable: true),
                    delivery_days = table.Column<int>(type: "integer", nullable: true),
                    installation_included = table.Column<bool>(type: "boolean", nullable: true),
                    pdf_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_offers", x => x.id);
                    table.CheckConstraint("ck_quotation_offers_totals", "subtotal >= 0 AND discount_total >= 0 AND tax_total >= 0 AND shipping_total >= 0 AND total_amount >= 0");
                    table.ForeignKey(
                        name: "FK_quotation_offers_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quotation_offers_file_assets_pdf_file_id",
                        column: x => x.pdf_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "quotation_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    customer_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
                    property_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    governorate = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    address_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    preferred_start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    budget_min = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    budget_max = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    preferred_contact_phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    preferred_contact_email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    accepted_offer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_quotation_requests_orders_converted_order_id",
                        column: x => x.converted_order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quotation_requests_property_types_property_type_id",
                        column: x => x.property_type_id,
                        principalTable: "property_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quotation_requests_quotation_offers_accepted_offer_id",
                        column: x => x.accepted_offer_id,
                        principalTable: "quotation_offers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "quotation_recipients",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    invited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    responded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_recipients", x => x.id);
                    table.ForeignKey(
                        name: "FK_quotation_recipients_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_quotation_recipients_quotation_requests_quotation_request_id",
                        column: x => x.quotation_request_id,
                        principalTable: "quotation_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "quotation_rooms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    quotation_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    label_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    quantity = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quotation_rooms", x => x.id);
                    table.CheckConstraint("ck_quotation_rooms_quantity", "quantity >= 1");
                    table.ForeignKey(
                        name: "FK_quotation_rooms_quotation_requests_quotation_request_id",
                        column: x => x.quotation_request_id,
                        principalTable: "quotation_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_quotation_rooms_room_types_room_type_id",
                        column: x => x.room_type_id,
                        principalTable: "room_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_property_types_slug",
                table: "property_types",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_quotation_items_category_id",
                table: "quotation_items",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_quotation_items_preferred_brand_id",
                table: "quotation_items",
                column: "preferred_brand_id");

            migrationBuilder.CreateIndex(
                name: "IX_quotation_items_product_variant_id",
                table: "quotation_items",
                column: "product_variant_id");

            migrationBuilder.CreateIndex(
                name: "ix_quotation_items_room",
                table: "quotation_items",
                column: "quotation_room_id");

            migrationBuilder.CreateIndex(
                name: "ix_quotation_offer_items_offer",
                table: "quotation_offer_items",
                column: "quotation_offer_id");

            migrationBuilder.CreateIndex(
                name: "IX_quotation_offer_items_product_variant_id",
                table: "quotation_offer_items",
                column: "product_variant_id");

            migrationBuilder.CreateIndex(
                name: "IX_quotation_offer_items_quotation_item_id",
                table: "quotation_offer_items",
                column: "quotation_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_quotation_offers_company_status",
                table: "quotation_offers",
                columns: new[] { "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_quotation_offers_pdf_file_id",
                table: "quotation_offers",
                column: "pdf_file_id");

            migrationBuilder.CreateIndex(
                name: "IX_quotation_offers_recipient_id",
                table: "quotation_offers",
                column: "recipient_id");

            migrationBuilder.CreateIndex(
                name: "ix_quotation_offers_request_status",
                table: "quotation_offers",
                columns: new[] { "quotation_request_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_quotation_offers_one_accepted",
                table: "quotation_offers",
                column: "quotation_request_id",
                unique: true,
                filter: "status = 'Accepted'");

            migrationBuilder.CreateIndex(
                name: "ux_quotation_offers_request_company_version",
                table: "quotation_offers",
                columns: new[] { "quotation_request_id", "company_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_quotation_recipients_company_status",
                table: "quotation_recipients",
                columns: new[] { "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_quotation_recipients_request_company",
                table: "quotation_recipients",
                columns: new[] { "quotation_request_id", "company_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_quotation_requests_customer_created",
                table: "quotation_requests",
                columns: new[] { "customer_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_quotation_requests_property_type_id",
                table: "quotation_requests",
                column: "property_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_quotation_requests_status_expires",
                table: "quotation_requests",
                columns: new[] { "status", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ux_quotation_requests_accepted_offer",
                table: "quotation_requests",
                column: "accepted_offer_id",
                unique: true,
                filter: "accepted_offer_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_quotation_requests_converted_order",
                table: "quotation_requests",
                column: "converted_order_id",
                unique: true,
                filter: "converted_order_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_quotation_requests_number",
                table: "quotation_requests",
                column: "request_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_quotation_rooms_request",
                table: "quotation_rooms",
                column: "quotation_request_id");

            migrationBuilder.CreateIndex(
                name: "IX_quotation_rooms_room_type_id",
                table: "quotation_rooms",
                column: "room_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_room_types_slug",
                table: "room_types",
                column: "slug",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_quotation_items_quotation_rooms_quotation_room_id",
                table: "quotation_items",
                column: "quotation_room_id",
                principalTable: "quotation_rooms",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_quotation_offer_items_quotation_offers_quotation_offer_id",
                table: "quotation_offer_items",
                column: "quotation_offer_id",
                principalTable: "quotation_offers",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_quotation_offers_quotation_recipients_recipient_id",
                table: "quotation_offers",
                column: "recipient_id",
                principalTable: "quotation_recipients",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_quotation_offers_quotation_requests_quotation_request_id",
                table: "quotation_offers",
                column: "quotation_request_id",
                principalTable: "quotation_requests",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.Sql(
                "CREATE SEQUENCE IF NOT EXISTS quotation_numbers START WITH 1 INCREMENT BY 1;");

            // RLS convention (migration EnableRowLevelSecurity): a new table is never left open.
            foreach (var table in new[]
                     {
                         "property_types", "room_types", "quotation_requests", "quotation_rooms",
                         "quotation_items", "quotation_recipients", "quotation_offers",
                         "quotation_offer_items",
                     })
            {
                migrationBuilder.Sql($"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS quotation_numbers;");

            migrationBuilder.DropForeignKey(
                name: "FK_quotation_requests_quotation_offers_accepted_offer_id",
                table: "quotation_requests");

            migrationBuilder.DropTable(
                name: "quotation_offer_items");

            migrationBuilder.DropTable(
                name: "quotation_items");

            migrationBuilder.DropTable(
                name: "quotation_rooms");

            migrationBuilder.DropTable(
                name: "room_types");

            migrationBuilder.DropTable(
                name: "quotation_offers");

            migrationBuilder.DropTable(
                name: "quotation_recipients");

            migrationBuilder.DropTable(
                name: "quotation_requests");

            migrationBuilder.DropTable(
                name: "property_types");

            migrationBuilder.AlterColumn<Guid>(
                name: "seller_offer_id",
                table: "order_items",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "product_variant_id",
                table: "order_items",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "product_id",
                table: "order_items",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
