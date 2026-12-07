using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Operations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "operations");

            migrationBuilder.CreateTable(
                name: "inspections",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inspection_date = table.Column<DateOnly>(type: "date", nullable: false),
                    inspector = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    outcome = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    defects_count = table.Column<short>(type: "smallint", nullable: false),
                    stage_before = table.Column<short>(type: "smallint", nullable: false),
                    stage_after = table.Column<short>(type: "smallint", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inspections", x => x.id);
                    table.CheckConstraint("ck_inspections_defects_count", "defects_count >= 0");
                    table.CheckConstraint("ck_inspections_inspector", "char_length(inspector) BETWEEN 1 AND 80");
                    table.CheckConstraint("ck_inspections_notes", "notes IS NULL OR char_length(notes) <= 500");
                    table.CheckConstraint("ck_inspections_outcome", "outcome IN ('pass','rework','reject')");
                    table.CheckConstraint("ck_inspections_stages", "stage_before BETWEEN 0 AND 5 AND stage_after BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "fk_inspections_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stations",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_en = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    doors_per_day = table.Column<int>(type: "integer", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    sort_order = table.Column<short>(type: "smallint", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stations", x => x.id);
                    table.CheckConstraint("ck_stations_doors_per_day", "doors_per_day BETWEEN 1 AND 1000");
                    table.CheckConstraint("ck_stations_kind", "kind IN ('cutting','assembly','finishing','packing')");
                    table.CheckConstraint("ck_stations_name", "char_length(name) BETWEEN 1 AND 80");
                    table.CheckConstraint("ck_stations_name_en", "name_en IS NULL OR char_length(name_en) <= 80");
                });

            migrationBuilder.CreateTable(
                name: "teams",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_en = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    kind = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teams", x => x.id);
                    table.CheckConstraint("ck_teams_kind", "kind IN ('delivery','installation')");
                    table.CheckConstraint("ck_teams_name", "char_length(name) BETWEEN 1 AND 80");
                    table.CheckConstraint("ck_teams_name_en", "name_en IS NULL OR char_length(name_en) <= 80");
                });

            migrationBuilder.CreateTable(
                name: "inspection_results",
                schema: "operations",
                columns: table => new
                {
                    inspection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    pass = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    item_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "check-item")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inspection_results", x => new { x.inspection_id, x.item_code });
                    table.CheckConstraint("ck_inspection_results_item_kind", "item_kind = 'check-item'");
                    table.CheckConstraint("ck_inspection_results_note", "note IS NULL OR char_length(note) <= 200");
                    table.ForeignKey(
                        name: "fk_inspection_results_inspections_inspection_id",
                        column: x => x.inspection_id,
                        principalSchema: "operations",
                        principalTable: "inspections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_inspection_results_lookups_item_kind_item_code",
                        columns: x => new { x.item_kind, x.item_code },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "jobs",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_date = table.Column<DateOnly>(type: "date", nullable: false),
                    time_window = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    address = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_jobs", x => x.id);
                    table.CheckConstraint("ck_jobs_address", "char_length(address) BETWEEN 1 AND 200");
                    table.CheckConstraint("ck_jobs_done", "status <> 'done' OR completed_at IS NOT NULL");
                    table.CheckConstraint("ck_jobs_kind", "kind IN ('delivery','installation')");
                    table.CheckConstraint("ck_jobs_notes", "notes IS NULL OR char_length(notes) <= 300");
                    table.CheckConstraint("ck_jobs_status", "status IN ('planned','on-the-way','done','failed')");
                    table.CheckConstraint("ck_jobs_time_window", "time_window IN ('am','pm')");
                    table.ForeignKey(
                        name: "fk_jobs_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_jobs_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "operations",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "team_members",
                schema: "operations",
                columns: table => new
                {
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_team_members", x => new { x.team_id, x.position });
                    table.CheckConstraint("ck_team_members_name", "char_length(name) BETWEEN 1 AND 80");
                    table.ForeignKey(
                        name: "fk_team_members_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "operations",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_inspection_results_failed",
                schema: "operations",
                table: "inspection_results",
                column: "item_code",
                filter: "NOT pass");

            migrationBuilder.CreateIndex(
                name: "ix_inspection_results_item",
                schema: "operations",
                table: "inspection_results",
                columns: new[] { "item_kind", "item_code" });

            migrationBuilder.CreateIndex(
                name: "ix_inspections_date",
                schema: "operations",
                table: "inspections",
                columns: new[] { "inspection_date", "id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_inspections_order_date",
                schema: "operations",
                table: "inspections",
                columns: new[] { "order_id", "inspection_date", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_jobs_date",
                schema: "operations",
                table: "jobs",
                column: "job_date");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_open",
                schema: "operations",
                table: "jobs",
                column: "job_date",
                filter: "status IN ('planned','on-the-way')");

            migrationBuilder.CreateIndex(
                name: "ix_jobs_order_kind_status",
                schema: "operations",
                table: "jobs",
                columns: new[] { "order_id", "kind", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_jobs_team_date",
                schema: "operations",
                table: "jobs",
                columns: new[] { "team_id", "job_date" });

            migrationBuilder.CreateIndex(
                name: "ux_jobs_live_per_order_kind",
                schema: "operations",
                table: "jobs",
                columns: new[] { "order_id", "kind" },
                unique: true,
                filter: "status <> 'failed'");

            migrationBuilder.CreateIndex(
                name: "ix_stations_active",
                schema: "operations",
                table: "stations",
                column: "kind",
                filter: "active");

            migrationBuilder.CreateIndex(
                name: "ix_teams_kind",
                schema: "operations",
                table: "teams",
                columns: new[] { "kind", "active" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inspection_results",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "jobs",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "stations",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "team_members",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "inspections",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "teams",
                schema: "operations");
        }
    }
}
