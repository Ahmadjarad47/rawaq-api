using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContractProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities");

            migrationBuilder.AddColumn<string>(
                name: "phase",
                schema: "sales",
                table: "orders",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "project_id",
                schema: "sales",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "contract_projects",
                schema: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    no = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    site = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    retention_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    retention_months = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)12),
                    expected_handover = table.Column<DateOnly>(type: "date", nullable: true),
                    handed_over_on = table.Column<DateOnly>(type: "date", nullable: true),
                    retention_released_on = table.Column<DateOnly>(type: "date", nullable: true),
                    retention_released_amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    name_search = table.Column<string>(type: "text", nullable: true, computedColumnSql: "translate(lower(name), 'أإآٱىة', 'اااايه')", stored: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contract_projects", x => x.id);
                    table.CheckConstraint("ck_contract_projects_handover", "(status = 'active') = (handed_over_on IS NULL)");
                    table.CheckConstraint("ck_contract_projects_name", "char_length(name) BETWEEN 2 AND 120");
                    table.CheckConstraint("ck_contract_projects_notes", "char_length(notes) <= 500");
                    table.CheckConstraint("ck_contract_projects_release", "(retention_released_on IS NULL) = (retention_released_amount IS NULL)");
                    table.CheckConstraint("ck_contract_projects_retention_months", "retention_months BETWEEN 0 AND 36");
                    table.CheckConstraint("ck_contract_projects_retention_percent", "retention_percent BETWEEN 0 AND 20");
                    table.CheckConstraint("ck_contract_projects_site", "char_length(site) BETWEEN 2 AND 200");
                    table.CheckConstraint("ck_contract_projects_status", "status IN ('active','handed-over','closed')");
                    table.ForeignKey(
                        name: "fk_contract_projects_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "crm",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contractor_prices",
                schema: "sales",
                columns: table => new
                {
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contractor_prices", x => new { x.customer_id, x.product_id });
                    table.CheckConstraint("ck_contractor_prices_price", "unit_price > 0 AND unit_price <= 99999.999");
                    table.ForeignKey(
                        name: "fk_contractor_prices_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "crm",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_contractor_prices_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "contractor_terms",
                schema: "sales",
                columns: table => new
                {
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    discount_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    default_retention_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    payment_terms_days = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contractor_terms", x => x.customer_id);
                    table.CheckConstraint("ck_contractor_terms_days", "payment_terms_days BETWEEN 0 AND 180");
                    table.CheckConstraint("ck_contractor_terms_discount", "discount_percent BETWEEN 0 AND 50");
                    table.CheckConstraint("ck_contractor_terms_notes", "char_length(notes) <= 300");
                    table.CheckConstraint("ck_contractor_terms_retention", "default_retention_percent BETWEEN 0 AND 20");
                    table.ForeignKey(
                        name: "fk_contractor_terms_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "crm",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_project_id",
                schema: "sales",
                table: "orders",
                column: "project_id",
                filter: "project_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_phase",
                schema: "sales",
                table: "orders",
                sql: "phase IS NULL OR project_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_phase_length",
                schema: "sales",
                table: "orders",
                sql: "char_length(phase) <= 60");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities",
                sql: "kind IN ('order','stage','payment','quote','customer','stock','production','quality','delivery','survey','project')");

            migrationBuilder.CreateIndex(
                name: "ix_contract_projects_customer_id_status",
                schema: "sales",
                table: "contract_projects",
                columns: new[] { "customer_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_contract_projects_name_search",
                schema: "sales",
                table: "contract_projects",
                column: "name_search")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_contract_projects_no",
                schema: "sales",
                table: "contract_projects",
                column: "no",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_contract_projects_status_created_at",
                schema: "sales",
                table: "contract_projects",
                columns: new[] { "status", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_contractor_prices_product_id",
                schema: "sales",
                table: "contractor_prices",
                column: "product_id");

            migrationBuilder.AddForeignKey(
                name: "fk_orders_contract_projects_project_id",
                schema: "sales",
                table: "orders",
                column: "project_id",
                principalSchema: "sales",
                principalTable: "contract_projects",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_orders_contract_projects_project_id",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropTable(
                name: "contract_projects",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "contractor_prices",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "contractor_terms",
                schema: "sales");

            migrationBuilder.DropIndex(
                name: "ix_orders_project_id",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_phase",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_phase_length",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "phase",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "project_id",
                schema: "sales",
                table: "orders");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities",
                sql: "kind IN ('order','stage','payment','quote','customer','stock','production','quality','delivery','survey')");
        }
    }
}
