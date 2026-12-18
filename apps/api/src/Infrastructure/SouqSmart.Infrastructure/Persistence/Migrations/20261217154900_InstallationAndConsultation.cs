using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InstallationAndConsultation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "consultation_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    customer_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
                    topic = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    preferred_date = table.Column<DateOnly>(type: "date", nullable: true),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    assigned_to_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    meeting_reference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    contact_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    preferred_slots = table.Column<string>(type: "jsonb", nullable: false),
                    attachment_file_ids = table.Column<string>(type: "jsonb", nullable: false),
                    visible_notes_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    visible_notes_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    outcome_summary_ar = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    outcome_summary_en = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consultation_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_consultation_requests_business_profiles_business_profile_id",
                        column: x => x.business_profile_id,
                        principalTable: "business_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_consultation_requests_user_accounts_assigned_to_user_id",
                        column: x => x.assigned_to_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_consultation_requests_user_accounts_customer_user_id",
                        column: x => x.customer_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_providers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contact_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    contact_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    coverage_governorates = table.Column<string>(type: "jsonb", nullable: false),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rating_average = table.Column<decimal>(type: "numeric(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0m),
                    rating_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_providers", x => x.id);
                    table.CheckConstraint("ck_service_providers_company", "type <> 'Company' OR company_id IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_service_providers_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_service_providers_user_accounts_user_id",
                        column: x => x.user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "installation_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    vendor_order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    customer_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_provider_id = table.Column<Guid>(type: "uuid", nullable: true),
                    address_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    order_item_ids = table.Column<string>(type: "jsonb", nullable: false),
                    open_item_set_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    product_summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    contact_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    preferred_windows = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_date = table.Column<DateOnly>(type: "date", nullable: true),
                    scheduled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    access_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    signature_file_asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    customer_photo_file_ids = table.Column<string>(type: "jsonb", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: true),
                    customer_comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    failure_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_installation_requests", x => x.id);
                    table.CheckConstraint("ck_installation_requests_rating", "rating IS NULL OR (rating >= 1 AND rating <= 5)");
                    table.ForeignKey(
                        name: "FK_installation_requests_file_assets_signature_file_asset_id",
                        column: x => x.signature_file_asset_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_installation_requests_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_installation_requests_service_providers_service_provider_id",
                        column: x => x.service_provider_id,
                        principalTable: "service_providers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_installation_requests_user_accounts_customer_user_id",
                        column: x => x.customer_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_installation_requests_vendor_orders_vendor_order_id",
                        column: x => x.vendor_order_id,
                        principalTable: "vendor_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "installation_appointments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    installation_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduled_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    scheduled_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    technician_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    completion_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    evidence_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    rescheduled_from_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_installation_appointments", x => x.id);
                    table.CheckConstraint("ck_installation_appointments_window", "scheduled_end > scheduled_start");
                    table.ForeignKey(
                        name: "FK_installation_appointments_file_assets_evidence_file_id",
                        column: x => x.evidence_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_installation_appointments_installation_appointments_resched~",
                        column: x => x.rescheduled_from_id,
                        principalTable: "installation_appointments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_installation_appointments_installation_requests_installatio~",
                        column: x => x.installation_request_id,
                        principalTable: "installation_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_installation_appointments_service_providers_service_provide~",
                        column: x => x.service_provider_id,
                        principalTable: "service_providers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_consultation_requests_assigned_status",
                table: "consultation_requests",
                columns: new[] { "assigned_to_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_consultation_requests_business_profile_id",
                table: "consultation_requests",
                column: "business_profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_consultation_requests_customer_created",
                table: "consultation_requests",
                columns: new[] { "customer_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_consultation_requests_status_scheduled",
                table: "consultation_requests",
                columns: new[] { "status", "scheduled_at" });

            migrationBuilder.CreateIndex(
                name: "ux_consultation_requests_number",
                table: "consultation_requests",
                column: "request_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_installation_appointments_evidence_file_id",
                table: "installation_appointments",
                column: "evidence_file_id");

            migrationBuilder.CreateIndex(
                name: "ix_installation_appointments_provider_start",
                table: "installation_appointments",
                columns: new[] { "service_provider_id", "scheduled_start" });

            migrationBuilder.CreateIndex(
                name: "ix_installation_appointments_request_id",
                table: "installation_appointments",
                column: "installation_request_id");

            migrationBuilder.CreateIndex(
                name: "IX_installation_appointments_rescheduled_from_id",
                table: "installation_appointments",
                column: "rescheduled_from_id");

            migrationBuilder.CreateIndex(
                name: "ix_installation_requests_customer_created",
                table: "installation_requests",
                columns: new[] { "customer_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_installation_requests_order_id",
                table: "installation_requests",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_installation_requests_provider_status",
                table: "installation_requests",
                columns: new[] { "service_provider_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_installation_requests_signature_file_asset_id",
                table: "installation_requests",
                column: "signature_file_asset_id");

            migrationBuilder.CreateIndex(
                name: "IX_installation_requests_vendor_order_id",
                table: "installation_requests",
                column: "vendor_order_id");

            migrationBuilder.CreateIndex(
                name: "ux_installation_requests_number",
                table: "installation_requests",
                column: "request_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_installation_requests_open_item_set",
                table: "installation_requests",
                columns: new[] { "customer_user_id", "open_item_set_key" },
                unique: true,
                filter: "status IN ('Requested', 'Assigned', 'Scheduled', 'InProgress')");

            migrationBuilder.CreateIndex(
                name: "ix_service_providers_company_id",
                table: "service_providers",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_service_providers_type_status",
                table: "service_providers",
                columns: new[] { "type", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_service_providers_user_id",
                table: "service_providers",
                column: "user_id",
                unique: true,
                filter: "user_id IS NOT NULL");

            migrationBuilder.Sql(
                "CREATE SEQUENCE IF NOT EXISTS installation_request_numbers START WITH 1 INCREMENT BY 1;");
            migrationBuilder.Sql(
                "CREATE SEQUENCE IF NOT EXISTS consultation_request_numbers START WITH 1 INCREMENT BY 1;");

            // RLS convention: a new table is never left open.
            foreach (var table in new[]
                     {
                         "service_providers", "installation_requests", "installation_appointments",
                         "consultation_requests",
                     })
            {
                migrationBuilder.Sql($"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS consultation_request_numbers;");
            migrationBuilder.Sql("DROP SEQUENCE IF EXISTS installation_request_numbers;");

            migrationBuilder.DropTable(
                name: "consultation_requests");

            migrationBuilder.DropTable(
                name: "installation_appointments");

            migrationBuilder.DropTable(
                name: "installation_requests");

            migrationBuilder.DropTable(
                name: "service_providers");
        }
    }
}
