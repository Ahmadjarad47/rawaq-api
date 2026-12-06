using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Catalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "products",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    family = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    family_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "door-family"),
                    type_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "door-type"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_products", x => x.id);
                    table.CheckConstraint("ck_products_description", "description IS NULL OR char_length(description) <= 1000");
                    table.CheckConstraint("ck_products_family_kind", "family_kind = 'door-family'");
                    table.CheckConstraint("ck_products_height", "height BETWEEN 180 AND 260");
                    table.CheckConstraint("ck_products_names", "char_length(name) BETWEEN 1 AND 120 AND char_length(name_en) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_products_price", "price > 0");
                    table.CheckConstraint("ck_products_slug", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(slug) <= 80");
                    table.CheckConstraint("ck_products_type_kind", "type_kind = 'door-type'");
                    table.CheckConstraint("ck_products_width", "width BETWEEN 60 AND 150");
                    table.ForeignKey(
                        name: "fk_products_lookups_family_kind_family",
                        columns: x => new { x.family_kind, x.family },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_products_lookups_type_kind_type",
                        columns: x => new { x.type_kind, x.type },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "boms",
                schema: "catalog",
                columns: table => new
                {
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cutting_min = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    assembly_min = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    finishing_min = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    packing_min = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_boms", x => x.product_id);
                    table.CheckConstraint("ck_boms_minutes", "cutting_min >= 0 AND assembly_min >= 0 AND finishing_min >= 0 AND packing_min >= 0");
                    table.ForeignKey(
                        name: "fk_boms_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cost_profiles",
                schema: "catalog",
                columns: table => new
                {
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    material_cost = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    labor_cost = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    overhead_pct = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cost_profiles", x => x.product_id);
                    table.CheckConstraint("ck_cost_profiles_costs", "material_cost >= 0 AND labor_cost >= 0");
                    table.CheckConstraint("ck_cost_profiles_overhead", "overhead_pct BETWEEN 0 AND 500");
                    table.ForeignKey(
                        name: "fk_cost_profiles_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "product_colors",
                schema: "catalog",
                columns: table => new
                {
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    sort_order = table.Column<short>(type: "smallint", nullable: false),
                    color_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "door-color")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_colors", x => new { x.product_id, x.color });
                    table.CheckConstraint("ck_product_colors_color_kind", "color_kind = 'door-color'");
                    table.CheckConstraint("ck_product_colors_sort_order", "sort_order >= 0");
                    table.ForeignKey(
                        name: "fk_product_colors_lookups_color_kind_color",
                        columns: x => new { x.color_kind, x.color },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_colors_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "bom_lines",
                schema: "catalog",
                columns: table => new
                {
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_no = table.Column<short>(type: "smallint", nullable: false),
                    stock_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    qty_per_door = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    waste_pct = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bom_lines", x => new { x.product_id, x.line_no });
                    table.CheckConstraint("ck_bom_lines_qty", "qty_per_door > 0");
                    table.CheckConstraint("ck_bom_lines_waste", "waste_pct BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "fk_bom_lines_boms_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "boms",
                        principalColumn: "product_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bom_lines_product_id_stock_item_id",
                schema: "catalog",
                table: "bom_lines",
                columns: new[] { "product_id", "stock_item_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bom_lines_stock_item_id",
                schema: "catalog",
                table: "bom_lines",
                column: "stock_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_colors_color_kind_color",
                schema: "catalog",
                table: "product_colors",
                columns: new[] { "color_kind", "color" });

            migrationBuilder.CreateIndex(
                name: "ix_products_active_family",
                schema: "catalog",
                table: "products",
                columns: new[] { "active", "family" });

            migrationBuilder.CreateIndex(
                name: "ix_products_family_kind_family",
                schema: "catalog",
                table: "products",
                columns: new[] { "family_kind", "family" });

            migrationBuilder.CreateIndex(
                name: "ix_products_slug",
                schema: "catalog",
                table: "products",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_products_type_kind_type",
                schema: "catalog",
                table: "products",
                columns: new[] { "type_kind", "type" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bom_lines",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cost_profiles",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "product_colors",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "boms",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "products",
                schema: "catalog");
        }
    }
}
