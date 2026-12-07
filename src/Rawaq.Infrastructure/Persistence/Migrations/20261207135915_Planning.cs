using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Planning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_bom_lines_product_id_stock_item_id",
                schema: "catalog",
                table: "bom_lines");

            migrationBuilder.AddColumn<int>(
                name: "lead_days",
                schema: "inventory",
                table: "stock_items",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "big_order_delivery_days",
                schema: "masterdata",
                table: "settings",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "big_order_doors",
                schema: "masterdata",
                table: "settings",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "default_supplier_lead_days",
                schema: "masterdata",
                table: "settings",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "delivery_days",
                schema: "masterdata",
                table: "settings",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<decimal>(
                name: "efficiency_pct",
                schema: "masterdata",
                table: "settings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 100m);

            migrationBuilder.AddColumn<int>(
                name: "min_lead_days",
                schema: "masterdata",
                table: "settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "rework_pct",
                schema: "masterdata",
                table: "settings",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "setup_minutes_per_order",
                schema: "masterdata",
                table: "settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "wait_hours",
                schema: "masterdata",
                table: "settings",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "color",
                schema: "catalog",
                table: "bom_lines",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "scales_with_area",
                schema: "catalog",
                table: "bom_lines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_items_lead_days",
                schema: "inventory",
                table: "stock_items",
                sql: "lead_days IS NULL OR lead_days BETWEEN 0 AND 365");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_big_order_delivery_days",
                schema: "masterdata",
                table: "settings",
                sql: "big_order_delivery_days BETWEEN delivery_days AND 30");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_big_order_doors",
                schema: "masterdata",
                table: "settings",
                sql: "big_order_doors BETWEEN 1 AND 10000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_default_supplier_lead_days",
                schema: "masterdata",
                table: "settings",
                sql: "default_supplier_lead_days BETWEEN 0 AND 365");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_delivery_days",
                schema: "masterdata",
                table: "settings",
                sql: "delivery_days BETWEEN 0 AND 30");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_efficiency_pct",
                schema: "masterdata",
                table: "settings",
                sql: "efficiency_pct BETWEEN 50 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_min_lead_days",
                schema: "masterdata",
                table: "settings",
                sql: "min_lead_days BETWEEN 0 AND 120");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_rework_pct",
                schema: "masterdata",
                table: "settings",
                sql: "rework_pct BETWEEN 0 AND 50");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_setup_minutes_per_order",
                schema: "masterdata",
                table: "settings",
                sql: "setup_minutes_per_order BETWEEN 0 AND 1440");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_wait_hours",
                schema: "masterdata",
                table: "settings",
                sql: "wait_hours BETWEEN 0 AND 240");

            migrationBuilder.CreateIndex(
                name: "ix_bom_lines_product_id_stock_item_id_color",
                schema: "catalog",
                table: "bom_lines",
                columns: new[] { "product_id", "stock_item_id", "color" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            // Existing data keeps its estimates (spec 12 section 2): the engine's former supplier leads and the area-scaled sheet materials.
            migrationBuilder.Sql("""
                UPDATE inventory.stock_items SET lead_days = CASE
                    WHEN material_key IN ('profile_white', 'profile_grey') THEN 5
                    WHEN material_key = 'board_wpc' THEN 12
                    WHEN material_key LIKE 'film\_%' THEN 7
                    WHEN material_key IN ('hinges', 'lock') THEN 4
                    WHEN material_key = 'handle' THEN 6
                    WHEN material_key = 'glass' THEN 5
                    WHEN material_key = 'edge' THEN 3 END
                WHERE material_key IS NOT NULL AND lead_days IS NULL;
                UPDATE catalog.bom_lines l SET scales_with_area = true
                FROM inventory.stock_items i
                WHERE i.id = l.stock_item_id AND (i.material_key LIKE 'profile\_%' OR i.material_key LIKE 'film\_%' OR i.material_key IN ('board_wpc', 'edge', 'glass'));
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_bom_lines_color",
                schema: "catalog",
                table: "bom_lines",
                sql: "color IS NULL OR char_length(color) BETWEEN 1 AND 40");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_items_lead_days",
                schema: "inventory",
                table: "stock_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_big_order_delivery_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_big_order_doors",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_default_supplier_lead_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_delivery_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_efficiency_pct",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_min_lead_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_rework_pct",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_setup_minutes_per_order",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_wait_hours",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropIndex(
                name: "ix_bom_lines_product_id_stock_item_id_color",
                schema: "catalog",
                table: "bom_lines");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bom_lines_color",
                schema: "catalog",
                table: "bom_lines");

            migrationBuilder.DropColumn(
                name: "lead_days",
                schema: "inventory",
                table: "stock_items");

            migrationBuilder.DropColumn(
                name: "big_order_delivery_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "big_order_doors",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "default_supplier_lead_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "delivery_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "efficiency_pct",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "min_lead_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "rework_pct",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "setup_minutes_per_order",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "wait_hours",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "color",
                schema: "catalog",
                table: "bom_lines");

            migrationBuilder.DropColumn(
                name: "scales_with_area",
                schema: "catalog",
                table: "bom_lines");

            migrationBuilder.CreateIndex(
                name: "ix_bom_lines_product_id_stock_item_id",
                schema: "catalog",
                table: "bom_lines",
                columns: new[] { "product_id", "stock_item_id" },
                unique: true);
        }
    }
}
