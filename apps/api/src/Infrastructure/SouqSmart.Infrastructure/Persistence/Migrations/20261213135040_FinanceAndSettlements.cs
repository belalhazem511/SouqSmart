using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FinanceAndSettlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "provider_event_id",
                table: "payments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "transfer_date",
                table: "payments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "transfer_declared_amount",
                table: "payments",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "transfer_reference",
                table: "payments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "transfer_sender_bank",
                table: "payments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "transfer_submitted_at",
                table: "payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "invoices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    vendor_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    company_id = table.Column<Guid>(type: "uuid", nullable: true),
                    issued_to_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    tax_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "EGP"),
                    pdf_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    void_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invoices", x => x.id);
                    table.CheckConstraint("ck_invoices_party", "order_id IS NOT NULL OR company_id IS NOT NULL OR issued_to_user_id IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_invoices_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invoices_file_assets_pdf_file_id",
                        column: x => x.pdf_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invoices_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invoices_user_accounts_issued_to_user_id",
                        column: x => x.issued_to_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invoices_vendor_orders_vendor_order_id",
                        column: x => x.vendor_order_id,
                        principalTable: "vendor_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "refunds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    refund_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vendor_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "EGP"),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: true),
                    processed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    provider_reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refunds", x => x.id);
                    table.CheckConstraint("ck_refunds_amount", "amount > 0");
                    table.ForeignKey(
                        name: "FK_refunds_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_refunds_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_refunds_user_accounts_processed_by",
                        column: x => x.processed_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_refunds_user_accounts_requested_by",
                        column: x => x.requested_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_refunds_vendor_orders_vendor_order_id",
                        column: x => x.vendor_order_id,
                        principalTable: "vendor_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "settlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    settlement_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    gross_sales = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    commission_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    refund_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    adjustment_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    net_payable = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "EGP"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    approved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    payment_reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settlements", x => x.id);
                    table.CheckConstraint("ck_settlements_period", "period_end >= period_start AND commission_total >= 0 AND refund_total >= 0");
                    table.ForeignKey(
                        name: "FK_settlements_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_settlements_user_accounts_approved_by",
                        column: x => x.approved_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "financial_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    vendor_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    refund_id = table.Column<Guid>(type: "uuid", nullable: true),
                    settlement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    company_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "EGP"),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_transactions", x => x.id);
                    table.ForeignKey(
                        name: "FK_financial_transactions_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_transactions_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_transactions_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_transactions_refunds_refund_id",
                        column: x => x.refund_id,
                        principalTable: "refunds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_transactions_settlements_settlement_id",
                        column: x => x.settlement_id,
                        principalTable: "settlements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_transactions_vendor_orders_vendor_order_id",
                        column: x => x.vendor_order_id,
                        principalTable: "vendor_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_payments_provider_event",
                table: "payments",
                column: "provider_event_id",
                unique: true,
                filter: "provider_event_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_payments_provider_reference",
                table: "payments",
                columns: new[] { "provider", "provider_reference" },
                unique: true,
                filter: "provider_reference IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_amount",
                table: "payments",
                sql: "amount > 0");

            migrationBuilder.CreateIndex(
                name: "ux_payment_groups_one_paid",
                table: "payment_groups",
                column: "order_id",
                unique: true,
                filter: "status = 'Paid'");

            migrationBuilder.CreateIndex(
                name: "ix_financial_transactions_company",
                table: "financial_transactions",
                columns: new[] { "company_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_transactions_order_id",
                table: "financial_transactions",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_transactions_refund_id",
                table: "financial_transactions",
                column: "refund_id");

            migrationBuilder.CreateIndex(
                name: "ix_financial_transactions_settlement",
                table: "financial_transactions",
                column: "settlement_id");

            migrationBuilder.CreateIndex(
                name: "ix_financial_transactions_type_created",
                table: "financial_transactions",
                columns: new[] { "type", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_financial_transactions_vendor_order",
                table: "financial_transactions",
                columns: new[] { "vendor_order_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_financial_transactions_payment_vendor_type",
                table: "financial_transactions",
                columns: new[] { "payment_id", "vendor_order_id", "type" },
                unique: true,
                filter: "payment_id IS NOT NULL AND vendor_order_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_company_type",
                table: "invoices",
                columns: new[] { "company_id", "type", "issued_at" });

            migrationBuilder.CreateIndex(
                name: "IX_invoices_issued_to_user_id",
                table: "invoices",
                column: "issued_to_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_order",
                table: "invoices",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "IX_invoices_pdf_file_id",
                table: "invoices",
                column: "pdf_file_id");

            migrationBuilder.CreateIndex(
                name: "IX_invoices_vendor_order_id",
                table: "invoices",
                column: "vendor_order_id");

            migrationBuilder.CreateIndex(
                name: "ux_invoices_number",
                table: "invoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refunds_order",
                table: "refunds",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_refunds_payment",
                table: "refunds",
                column: "payment_id");

            migrationBuilder.CreateIndex(
                name: "IX_refunds_processed_by",
                table: "refunds",
                column: "processed_by");

            migrationBuilder.CreateIndex(
                name: "IX_refunds_requested_by",
                table: "refunds",
                column: "requested_by");

            migrationBuilder.CreateIndex(
                name: "ix_refunds_status",
                table: "refunds",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_refunds_vendor_order_id",
                table: "refunds",
                column: "vendor_order_id");

            migrationBuilder.CreateIndex(
                name: "ux_refunds_number",
                table: "refunds",
                column: "refund_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_refunds_provider_reference",
                table: "refunds",
                column: "provider_reference",
                unique: true,
                filter: "provider_reference IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_settlements_approved_by",
                table: "settlements",
                column: "approved_by");

            migrationBuilder.CreateIndex(
                name: "ix_settlements_company_status",
                table: "settlements",
                columns: new[] { "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_settlements_company_period",
                table: "settlements",
                columns: new[] { "company_id", "period_start", "period_end" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_settlements_number",
                table: "settlements",
                column: "settlement_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_settlements_payment_reference",
                table: "settlements",
                column: "payment_reference",
                unique: true,
                filter: "payment_reference IS NOT NULL");

            migrationBuilder.Sql(
                "CREATE SEQUENCE IF NOT EXISTS invoice_numbers START WITH 1 INCREMENT BY 1;");
            migrationBuilder.Sql(
                "CREATE SEQUENCE IF NOT EXISTS settlement_numbers START WITH 1 INCREMENT BY 1;");

            // RLS convention (migration EnableRowLevelSecurity): a new table is never left open.
            foreach (var table in new[]
                     {
                         "financial_transactions", "settlements", "refunds", "invoices",
                     })
            {
                migrationBuilder.Sql($"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS invoice_numbers;");
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS settlement_numbers;");

            migrationBuilder.DropTable(
                name: "financial_transactions");

            migrationBuilder.DropTable(
                name: "invoices");

            migrationBuilder.DropTable(
                name: "refunds");

            migrationBuilder.DropTable(
                name: "settlements");

            migrationBuilder.DropIndex(
                name: "ux_payments_provider_event",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ux_payments_provider_reference",
                table: "payments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_amount",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ux_payment_groups_one_paid",
                table: "payment_groups");

            migrationBuilder.DropColumn(
                name: "provider_event_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "transfer_date",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "transfer_declared_amount",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "transfer_reference",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "transfer_sender_bank",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "transfer_submitted_at",
                table: "payments");
        }
    }
}
