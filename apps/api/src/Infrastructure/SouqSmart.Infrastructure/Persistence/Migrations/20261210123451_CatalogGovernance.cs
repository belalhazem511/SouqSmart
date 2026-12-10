using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSmart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogGovernance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "brand_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    logo_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    website = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    note = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_brand_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_brand_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_brand_requests_brands_created_brand_id",
                        column: x => x.created_brand_id,
                        principalTable: "brands",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_brand_requests_companies_requested_by_company_id",
                        column: x => x.requested_by_company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_brand_requests_file_assets_logo_file_id",
                        column: x => x.logo_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_brand_requests_user_accounts_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "category_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description_ar = table.Column<string>(type: "text", nullable: true),
                    description_en = table.Column<string>(type: "text", nullable: true),
                    icon_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    note = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_category_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_category_requests_categories_created_category_id",
                        column: x => x.created_category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_category_requests_categories_parent_category_id",
                        column: x => x.parent_category_id,
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_category_requests_companies_requested_by_company_id",
                        column: x => x.requested_by_company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_category_requests_file_assets_icon_file_id",
                        column: x => x.icon_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_category_requests_user_accounts_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "compatibility_rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    result = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    condition_text_ar = table.Column<string>(type: "text", nullable: true),
                    condition_text_en = table.Column<string>(type: "text", nullable: true),
                    evidence_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    evidence_reference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    evidence_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    verified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    effective_from = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compatibility_rules", x => x.id);
                    table.CheckConstraint("ck_compatibility_rules_distinct", "source_product_id <> target_product_id");
                    table.CheckConstraint("ck_compatibility_rules_published_evidence", "status <> 'Published' OR (verified_by IS NOT NULL AND verified_at IS NOT NULL AND evidence_type IS NOT NULL AND length(btrim(evidence_reference)) > 0 AND (result <> 'Conditional' OR (condition_text_ar IS NOT NULL AND condition_text_en IS NOT NULL)))");
                    table.ForeignKey(
                        name: "FK_compatibility_rules_file_assets_evidence_file_id",
                        column: x => x.evidence_file_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_compatibility_rules_products_source_product_id",
                        column: x => x.source_product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_compatibility_rules_products_target_product_id",
                        column: x => x.target_product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_compatibility_rules_user_accounts_verified_by",
                        column: x => x.verified_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_import_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    format = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    total_rows = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    valid_rows = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    error_rows = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    applied_rows = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    failed_rows = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    validation_summary = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_import_jobs", x => x.id);
                    table.CheckConstraint("ck_product_import_jobs_counts", "total_rows >= 0 AND valid_rows >= 0 AND error_rows >= 0 AND applied_rows >= 0 AND failed_rows >= 0");
                    table.ForeignKey(
                        name: "FK_product_import_jobs_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_import_jobs_file_assets_file_asset_id",
                        column: x => x.file_asset_id,
                        principalTable: "file_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_import_jobs_user_accounts_uploaded_by_user_id",
                        column: x => x.uploaded_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_review_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    review_notes = table.Column<string>(type: "text", nullable: true),
                    snapshot = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    snapshot_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_review_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_product_review_requests_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_review_requests_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_review_requests_user_accounts_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_review_requests_user_accounts_submitted_by_user_id",
                        column: x => x.submitted_by_user_id,
                        principalTable: "user_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_compatibility",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    compatible_with_product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    result = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    compatibility_rule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    evidence_summary_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    evidence_summary_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_compatibility", x => x.id);
                    table.CheckConstraint("ck_product_compatibility_distinct", "product_id <> compatible_with_product_id");
                    table.ForeignKey(
                        name: "FK_product_compatibility_compatibility_rules_compatibility_rul~",
                        column: x => x.compatibility_rule_id,
                        principalTable: "compatibility_rules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_compatibility_products_compatible_with_product_id",
                        column: x => x.compatible_with_product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_product_compatibility_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_brand_requests_company",
                table: "brand_requests",
                column: "requested_by_company_id");

            migrationBuilder.CreateIndex(
                name: "IX_brand_requests_logo_file_id",
                table: "brand_requests",
                column: "logo_file_id");

            migrationBuilder.CreateIndex(
                name: "IX_brand_requests_reviewed_by",
                table: "brand_requests",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "ix_brand_requests_status_created",
                table: "brand_requests",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_brand_requests_created_brand",
                table: "brand_requests",
                column: "created_brand_id",
                unique: true,
                filter: "created_brand_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_category_requests_company",
                table: "category_requests",
                column: "requested_by_company_id");

            migrationBuilder.CreateIndex(
                name: "IX_category_requests_icon_file_id",
                table: "category_requests",
                column: "icon_file_id");

            migrationBuilder.CreateIndex(
                name: "IX_category_requests_parent_category_id",
                table: "category_requests",
                column: "parent_category_id");

            migrationBuilder.CreateIndex(
                name: "IX_category_requests_reviewed_by",
                table: "category_requests",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "ix_category_requests_status_created",
                table: "category_requests",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_category_requests_created_category",
                table: "category_requests",
                column: "created_category_id",
                unique: true,
                filter: "created_category_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_compatibility_rules_evidence_file_id",
                table: "compatibility_rules",
                column: "evidence_file_id");

            migrationBuilder.CreateIndex(
                name: "ix_compatibility_rules_pair_effective",
                table: "compatibility_rules",
                columns: new[] { "source_product_id", "target_product_id", "effective_from" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_compatibility_rules_source_status",
                table: "compatibility_rules",
                columns: new[] { "source_product_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_compatibility_rules_target_status",
                table: "compatibility_rules",
                columns: new[] { "target_product_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_compatibility_rules_verified_by",
                table: "compatibility_rules",
                column: "verified_by");

            migrationBuilder.CreateIndex(
                name: "IX_product_compatibility_compatibility_rule_id",
                table: "product_compatibility",
                column: "compatibility_rule_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_compatibility_compatible_with_product_id",
                table: "product_compatibility",
                column: "compatible_with_product_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_compatibility_product_result",
                table: "product_compatibility",
                columns: new[] { "product_id", "result" });

            migrationBuilder.CreateIndex(
                name: "ux_product_compatibility_pair",
                table: "product_compatibility",
                columns: new[] { "product_id", "compatible_with_product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_import_jobs_company_status",
                table: "product_import_jobs",
                columns: new[] { "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_product_import_jobs_expires_at",
                table: "product_import_jobs",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_product_import_jobs_file_asset_id",
                table: "product_import_jobs",
                column: "file_asset_id");

            migrationBuilder.CreateIndex(
                name: "IX_product_import_jobs_uploaded_by_user_id",
                table: "product_import_jobs",
                column: "uploaded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_review_requests_company_status",
                table: "product_review_requests",
                columns: new[] { "company_id", "status" });

            // One open request per company and normalized name: the contract's idempotency rule,
            // enforced by the database so two concurrent submissions cannot both insert.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_brand_requests_pending_name ON brand_requests (requested_by_company_id, lower(name_en)) "
                + "WHERE status = 'Pending';");

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_category_requests_pending_name ON category_requests "
                + "(requested_by_company_id, coalesce(parent_category_id, '00000000-0000-0000-0000-000000000000'::uuid), lower(name_en)) "
                + "WHERE status = 'Pending';");

            migrationBuilder.CreateIndex(
                name: "ix_product_review_requests_product_revision",
                table: "product_review_requests",
                columns: new[] { "product_id", "revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_review_requests_reviewed_by",
                table: "product_review_requests",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "ix_product_review_requests_status_created",
                table: "product_review_requests",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_product_review_requests_submitted_by_user_id",
                table: "product_review_requests",
                column: "submitted_by_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "brand_requests");

            migrationBuilder.DropTable(
                name: "category_requests");

            migrationBuilder.DropTable(
                name: "product_compatibility");

            migrationBuilder.DropTable(
                name: "product_import_jobs");

            migrationBuilder.DropTable(
                name: "product_review_requests");

            migrationBuilder.DropTable(
                name: "compatibility_rules");
        }
    }
}
