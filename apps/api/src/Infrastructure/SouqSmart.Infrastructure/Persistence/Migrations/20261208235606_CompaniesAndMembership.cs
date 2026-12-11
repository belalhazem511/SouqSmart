using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompaniesAndMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "active_company_id",
                table: "sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "company_types",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    description_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "companies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    legal_name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    legal_name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description_ar = table.Column<string>(type: "text", nullable: true),
                    description_en = table.Column<string>(type: "text", nullable: true),
                    company_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    logo_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cover_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    website = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    tax_registration_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    commercial_register_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    address_governorate = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    address_city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    address_line_1 = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    working_hours = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    year_founded = table.Column<short>(type: "smallint", nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    selling_paused = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    rejection_reason_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    rejection_reason_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    rejection_reason_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    rating_average = table.Column<decimal>(type: "numeric(3,2)", nullable: false, defaultValue: 0m),
                    rating_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_companies", x => x.id);
                    table.ForeignKey(
                        name: "FK_companies_company_types_company_type_id",
                        column: x => x.company_type_id,
                        principalTable: "company_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_companies_file_assets_cover_file_id",
                        column: x => x.cover_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_companies_file_assets_logo_file_id",
                        column: x => x.logo_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_approval_reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reviewer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    note_ar = table.Column<string>(type: "text", nullable: true),
                    note_en = table.Column<string>(type: "text", nullable: true),
                    reason_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_approval_reviews", x => x.id);
                    table.ForeignKey(
                        name: "FK_company_approval_reviews_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_company_approval_reviews_user_accounts_reviewer_id",
                        column: x => x.reviewer_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_badges",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    badge_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    awarded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    awarded_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_badges", x => x.id);
                    table.ForeignKey(
                        name: "FK_company_badges_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_company_badges_user_accounts_awarded_by",
                        column: x => x.awarded_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    issued_at = table.Column<DateOnly>(type: "date", nullable: true),
                    expires_at = table.Column<DateOnly>(type: "date", nullable: true),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_documents", x => x.id);
                    table.ForeignKey(
                        name: "FK_company_documents_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_company_documents_file_assets_file_asset_id",
                        column: x => x.file_asset_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_company_documents_user_accounts_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_memberships",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    invited_by = table.Column<Guid>(type: "uuid", nullable: true),
                    invited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_memberships", x => x.id);
                    table.ForeignKey(
                        name: "FK_company_memberships_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_company_memberships_user_accounts_invited_by",
                        column: x => x.invited_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_company_memberships_user_accounts_user_account_id",
                        column: x => x.user_account_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_areas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    country_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, defaultValue: "EG"),
                    governorate = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: ""),
                    district = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: ""),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_areas", x => x.id);
                    table.ForeignKey(
                        name: "FK_service_areas_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "company_types",
                columns: new[] { "id", "code", "description_ar", "description_en", "is_active", "name_ar", "name_en", "sort_order" },
                values: new object[,]
                {
                    { new Guid("0192f000-0000-7000-8000-0000000000a1"), "Vendor", null, null, true, "بائع", "Vendor", 1 },
                    { new Guid("0192f000-0000-7000-8000-0000000000a2"), "Installer", null, null, true, "فني تركيب", "Installer", 2 },
                    { new Guid("0192f000-0000-7000-8000-0000000000a3"), "Distributor", null, null, true, "موزع", "Distributor", 3 },
                    { new Guid("0192f000-0000-7000-8000-0000000000a4"), "ServiceProvider", null, null, true, "مزود خدمة", "Service provider", 4 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_sessions_active_company_id",
                table: "sessions",
                column: "active_company_id");

            migrationBuilder.CreateIndex(
                name: "ix_companies_commercial_register",
                table: "companies",
                column: "commercial_register_number",
                unique: true,
                filter: "commercial_register_number IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_companies_company_type_id",
                table: "companies",
                column: "company_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_companies_cover_file_id",
                table: "companies",
                column: "cover_file_id");

            migrationBuilder.CreateIndex(
                name: "ix_companies_is_verified",
                table: "companies",
                column: "is_verified");

            migrationBuilder.CreateIndex(
                name: "IX_companies_logo_file_id",
                table: "companies",
                column: "logo_file_id");

            migrationBuilder.CreateIndex(
                name: "ix_companies_slug",
                table: "companies",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_companies_status",
                table: "companies",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_companies_tax_number",
                table: "companies",
                column: "tax_registration_number",
                unique: true,
                filter: "tax_registration_number IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_company_approval_reviews_company_revision",
                table: "company_approval_reviews",
                columns: new[] { "company_id", "revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_company_approval_reviews_reviewer_id",
                table: "company_approval_reviews",
                column: "reviewer_id");

            migrationBuilder.CreateIndex(
                name: "ix_company_approval_reviews_status",
                table: "company_approval_reviews",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_company_badges_awarded_by",
                table: "company_badges",
                column: "awarded_by");

            migrationBuilder.CreateIndex(
                name: "ix_company_badges_company_expires",
                table: "company_badges",
                columns: new[] { "company_id", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ix_company_badges_unique",
                table: "company_badges",
                columns: new[] { "company_id", "badge_type", "awarded_at" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_company_documents_company_type",
                table: "company_documents",
                columns: new[] { "company_id", "document_type" });

            migrationBuilder.CreateIndex(
                name: "IX_company_documents_file_asset_id",
                table: "company_documents",
                column: "file_asset_id");

            migrationBuilder.CreateIndex(
                name: "IX_company_documents_reviewed_by",
                table: "company_documents",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "ix_company_documents_unique_file",
                table: "company_documents",
                columns: new[] { "company_id", "document_type", "file_asset_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_company_memberships_company_user",
                table: "company_memberships",
                columns: new[] { "company_id", "user_account_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_company_memberships_invited_by",
                table: "company_memberships",
                column: "invited_by");

            migrationBuilder.CreateIndex(
                name: "ix_company_memberships_user_status",
                table: "company_memberships",
                columns: new[] { "user_account_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_company_memberships_active_owner",
                table: "company_memberships",
                column: "company_id",
                unique: true,
                filter: "role = 'Owner' AND status = 'Active'");

            migrationBuilder.CreateIndex(
                name: "ix_company_types_code",
                table: "company_types",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_service_areas_governorate",
                table: "service_areas",
                columns: new[] { "governorate", "service_kind" });

            migrationBuilder.CreateIndex(
                name: "ix_service_areas_unique",
                table: "service_areas",
                columns: new[] { "company_id", "service_kind", "governorate", "city", "district" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_sessions_companies_active_company_id",
                table: "sessions",
                column: "active_company_id",
                principalTable: "companies",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_sessions_companies_active_company_id",
                table: "sessions");

            migrationBuilder.DropTable(
                name: "company_approval_reviews");

            migrationBuilder.DropTable(
                name: "company_badges");

            migrationBuilder.DropTable(
                name: "company_documents");

            migrationBuilder.DropTable(
                name: "company_memberships");

            migrationBuilder.DropTable(
                name: "service_areas");

            migrationBuilder.DropTable(
                name: "companies");

            migrationBuilder.DropTable(
                name: "company_types");

            migrationBuilder.DropIndex(
                name: "ix_sessions_active_company_id",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "active_company_id",
                table: "sessions");
        }
    }
}
