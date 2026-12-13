using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MarginWatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "cost_from_receipt",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<short>(
                name: "margin_lookback_days",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)30);

            migrationBuilder.AddColumn<decimal>(
                name: "min_margin_percent",
                schema: "masterdata",
                table: "settings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 25m);

            migrationBuilder.CreateTable(
                name: "cost_changes",
                schema: "inventory",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    old_cost = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    new_cost = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_ref = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    changed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cost_changes", x => x.id);
                    table.CheckConstraint("ck_cost_changes_changed", "new_cost <> old_cost");
                    table.CheckConstraint("ck_cost_changes_new_cost", "new_cost >= 0");
                    table.CheckConstraint("ck_cost_changes_old_cost", "old_cost >= 0");
                    table.CheckConstraint("ck_cost_changes_source", "source IN ('manual','po-receive','import')");
                    table.ForeignKey(
                        name: "fk_cost_changes_stock_items_stock_item_id",
                        column: x => x.stock_item_id,
                        principalSchema: "inventory",
                        principalTable: "stock_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "margin_alert_marks",
                schema: "inventory",
                columns: table => new
                {
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    marked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_margin_alert_marks", x => new { x.kind, x.line_id });
                    table.CheckConstraint("ck_margin_alert_marks_kind", "kind IN ('quote','order')");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_margin_lookback_days",
                schema: "masterdata",
                table: "settings",
                sql: "margin_lookback_days BETWEEN 1 AND 365");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_min_margin_percent",
                schema: "masterdata",
                table: "settings",
                sql: "min_margin_percent BETWEEN 0 AND 90");

            migrationBuilder.CreateIndex(
                name: "ix_cost_changes_at",
                schema: "inventory",
                table: "cost_changes",
                column: "changed_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_cost_changes_item_at",
                schema: "inventory",
                table: "cost_changes",
                columns: new[] { "stock_item_id", "changed_at" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cost_changes",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "margin_alert_marks",
                schema: "inventory");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_margin_lookback_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_min_margin_percent",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "cost_from_receipt",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "margin_lookback_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "min_margin_percent",
                schema: "masterdata",
                table: "settings");
        }
    }
}
