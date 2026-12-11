using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SiteSurvey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_quotes_source",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities");

            migrationBuilder.AddColumn<Guid>(
                name: "survey_id",
                schema: "sales",
                table: "quotes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "surveys",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_id = table.Column<Guid>(type: "uuid", nullable: true),
                    no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quote_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contact_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    address = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    city = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    visit_date = table.Column<DateOnly>(type: "date", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    surveyor = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    converted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    phone_digits = table.Column<string>(type: "text", nullable: true, computedColumnSql: "regexp_replace(phone, '[^0-9]', '', 'g')", stored: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_surveys", x => x.id);
                    table.CheckConstraint("ck_surveys_address", "char_length(address) BETWEEN 2 AND 200");
                    table.CheckConstraint("ck_surveys_cancelled", "status <> 'cancelled' OR cancelled_at IS NOT NULL");
                    table.CheckConstraint("ck_surveys_city", "city IS NULL OR char_length(city) <= 80");
                    table.CheckConstraint("ck_surveys_contact_name", "char_length(contact_name) BETWEEN 2 AND 120");
                    table.CheckConstraint("ck_surveys_converted", "status <> 'converted' OR converted_at IS NOT NULL");
                    table.CheckConstraint("ck_surveys_notes", "notes IS NULL OR char_length(notes) <= 500");
                    table.CheckConstraint("ck_surveys_phone_digits", "length(phone_digits) >= 8");
                    table.CheckConstraint("ck_surveys_status", "status IN ('draft','submitted','converted','cancelled')");
                    table.CheckConstraint("ck_surveys_surveyor", "surveyor IS NULL OR char_length(surveyor) <= 80");
                    table.ForeignKey(
                        name: "fk_surveys_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "crm",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_surveys_quotes_quote_id",
                        column: x => x.quote_id,
                        principalSchema: "sales",
                        principalTable: "quotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_surveys_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "operations",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "survey_openings",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    survey_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_id = table.Column<Guid>(type: "uuid", nullable: true),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    width = table.Column<short>(type: "smallint", nullable: false),
                    height = table.Column<short>(type: "smallint", nullable: false),
                    wall_depth = table.Column<short>(type: "smallint", nullable: true),
                    direction = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: true),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    accessory_codes = table.Column<string[]>(type: "text[]", nullable: true),
                    qty = table.Column<short>(type: "smallint", nullable: false),
                    notes = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_survey_openings", x => x.id);
                    table.CheckConstraint("ck_survey_openings_direction", "direction IN ('left-in','right-in','left-out','right-out','double','sliding')");
                    table.CheckConstraint("ck_survey_openings_height", "height BETWEEN 30 AND 1000");
                    table.CheckConstraint("ck_survey_openings_label", "char_length(label) BETWEEN 1 AND 60");
                    table.CheckConstraint("ck_survey_openings_notes", "notes IS NULL OR char_length(notes) <= 200");
                    table.CheckConstraint("ck_survey_openings_position", "position BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_survey_openings_qty", "qty BETWEEN 1 AND 50");
                    table.CheckConstraint("ck_survey_openings_wall_depth", "wall_depth IS NULL OR wall_depth BETWEEN 5 AND 80");
                    table.CheckConstraint("ck_survey_openings_width", "width BETWEEN 30 AND 1000");
                    table.ForeignKey(
                        name: "fk_survey_openings_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_survey_openings_surveys_survey_id",
                        column: x => x.survey_id,
                        principalSchema: "operations",
                        principalTable: "surveys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_quotes_survey",
                schema: "sales",
                table: "quotes",
                column: "survey_id",
                filter: "survey_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_quotes_source",
                schema: "sales",
                table: "quotes",
                sql: "source IN ('configurator','contact','survey')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities",
                sql: "kind IN ('order','stage','payment','quote','customer','stock','production','quality','delivery','survey')");

            migrationBuilder.CreateIndex(
                name: "ix_survey_openings_product",
                schema: "operations",
                table: "survey_openings",
                column: "product_id",
                filter: "product_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_survey_openings_survey_position",
                schema: "operations",
                table: "survey_openings",
                columns: new[] { "survey_id", "position" });

            migrationBuilder.CreateIndex(
                name: "ux_survey_openings_client_id",
                schema: "operations",
                table: "survey_openings",
                columns: new[] { "survey_id", "client_id" },
                unique: true,
                filter: "client_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_surveys_customer",
                schema: "operations",
                table: "surveys",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_surveys_quote",
                schema: "operations",
                table: "surveys",
                column: "quote_id",
                filter: "quote_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_surveys_status_visit",
                schema: "operations",
                table: "surveys",
                columns: new[] { "status", "visit_date" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_surveys_team_visit",
                schema: "operations",
                table: "surveys",
                columns: new[] { "team_id", "visit_date" });

            migrationBuilder.CreateIndex(
                name: "ux_surveys_client_id",
                schema: "operations",
                table: "surveys",
                column: "client_id",
                unique: true,
                filter: "client_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_surveys_no",
                schema: "operations",
                table: "surveys",
                column: "no",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_quotes_surveys_survey_id",
                schema: "sales",
                table: "quotes",
                column: "survey_id",
                principalSchema: "operations",
                principalTable: "surveys",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_quotes_surveys_survey_id",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropTable(
                name: "survey_openings",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "surveys",
                schema: "operations");

            migrationBuilder.DropIndex(
                name: "ix_quotes_survey",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_quotes_source",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "survey_id",
                schema: "sales",
                table: "quotes");

            migrationBuilder.AddCheckConstraint(
                name: "ck_quotes_source",
                schema: "sales",
                table: "quotes",
                sql: "source IN ('configurator','contact')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities",
                sql: "kind IN ('order','stage','payment','quote','customer','stock','production','quality','delivery')");
        }
    }
}
