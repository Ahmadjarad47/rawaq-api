using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "inventory");

            migrationBuilder.CreateTable(
                name: "purchase_orders",
                schema: "inventory",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    no = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    supplier = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, defaultValue: ""),
                    po_date = table.Column<DateOnly>(type: "date", nullable: false),
                    expected_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    total = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_purchase_orders", x => x.id);
                    table.CheckConstraint("ck_purchase_orders_dates", "expected_date >= po_date");
                    table.CheckConstraint("ck_purchase_orders_status", "status IN ('draft','sent','received','cancelled')");
                    table.CheckConstraint("ck_purchase_orders_supplier", "status = 'draft' OR char_length(btrim(supplier)) > 0");
                    table.CheckConstraint("ck_purchase_orders_total", "total >= 0");
                });

            migrationBuilder.CreateTable(
                name: "stock_items",
                schema: "inventory",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false, defaultValue: 0m),
                    min_qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                    cost = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    supplier = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    material_key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    category_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "stock-category"),
                    name_search = table.Column<string>(type: "text", nullable: true, computedColumnSql: "translate(lower(name), 'أإآٱىة', 'اااايه')", stored: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_items", x => x.id);
                    table.CheckConstraint("ck_stock_items_category_kind", "category_kind = 'stock-category'");
                    table.CheckConstraint("ck_stock_items_cost", "cost >= 0");
                    table.CheckConstraint("ck_stock_items_material_key", "material_key IS NULL OR material_key IN ('profile_white','profile_grey','board_wpc','film_walnut','film_oak','film_black','hinges','lock','handle','glass','edge')");
                    table.CheckConstraint("ck_stock_items_min_qty", "min_qty >= 0");
                    table.CheckConstraint("ck_stock_items_name", "char_length(name) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_stock_items_qty", "qty >= 0");
                    table.CheckConstraint("ck_stock_items_unit", "char_length(unit) BETWEEN 1 AND 20");
                    table.ForeignKey(
                        name: "fk_stock_items_lookups_category_kind_category",
                        columns: x => new { x.category_kind, x.category },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vouchers",
                schema: "inventory",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    no = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    voucher_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    issued_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vouchers", x => x.id);
                    table.CheckConstraint("ck_vouchers_cancelled", "status <> 'cancelled' OR cancelled_at IS NOT NULL");
                    table.CheckConstraint("ck_vouchers_issued", "status <> 'issued' OR issued_at IS NOT NULL");
                    table.CheckConstraint("ck_vouchers_status", "status IN ('draft','issued','cancelled')");
                    table.ForeignKey(
                        name: "fk_vouchers_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "po_lines",
                schema: "inventory",
                columns: table => new
                {
                    po_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    line_no = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_po_lines", x => new { x.po_id, x.item_id });
                    table.CheckConstraint("ck_po_lines_qty", "qty > 0");
                    table.CheckConstraint("ck_po_lines_unit_cost", "unit_cost >= 0");
                    table.ForeignKey(
                        name: "fk_po_lines_purchase_orders_po_id",
                        column: x => x.po_id,
                        principalSchema: "inventory",
                        principalTable: "purchase_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_po_lines_stock_items_item_id",
                        column: x => x.item_id,
                        principalSchema: "inventory",
                        principalTable: "stock_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_moves",
                schema: "inventory",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                    delta = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                    balance_after = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                    on_date = table.Column<DateOnly>(type: "date", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    @ref = table.Column<string>(name: "ref", type: "character varying(40)", maxLength: 40, nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_moves", x => x.id);
                    table.CheckConstraint("ck_stock_moves_balance_after", "balance_after >= 0");
                    table.CheckConstraint("ck_stock_moves_delta", "(kind = 'in' AND delta > 0) OR (kind = 'out' AND delta <= 0) OR kind = 'adjust'");
                    table.CheckConstraint("ck_stock_moves_kind", "kind IN ('in','out','adjust')");
                    table.CheckConstraint("ck_stock_moves_qty", "qty >= 0");
                    table.CheckConstraint("ck_stock_moves_source", "source IN ('manual','opening','voucher-issue','voucher-cancel','po-receive')");
                    table.ForeignKey(
                        name: "fk_stock_moves_stock_items_item_id",
                        column: x => x.item_id,
                        principalSchema: "inventory",
                        principalTable: "stock_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "voucher_lines",
                schema: "inventory",
                columns: table => new
                {
                    voucher_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                    line_no = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_voucher_lines", x => new { x.voucher_id, x.item_id });
                    table.CheckConstraint("ck_voucher_lines_qty", "qty > 0");
                    table.ForeignKey(
                        name: "fk_voucher_lines_stock_items_item_id",
                        column: x => x.item_id,
                        principalSchema: "inventory",
                        principalTable: "stock_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_voucher_lines_vouchers_voucher_id",
                        column: x => x.voucher_id,
                        principalSchema: "inventory",
                        principalTable: "vouchers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_po_lines_item",
                schema: "inventory",
                table: "po_lines",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "ix_purchase_orders_date",
                schema: "inventory",
                table: "purchase_orders",
                columns: new[] { "po_date", "no" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_purchase_orders_open",
                schema: "inventory",
                table: "purchase_orders",
                column: "status",
                filter: "status IN ('draft','sent')");

            migrationBuilder.CreateIndex(
                name: "ux_purchase_orders_no",
                schema: "inventory",
                table: "purchase_orders",
                column: "no",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_items_category",
                schema: "inventory",
                table: "stock_items",
                columns: new[] { "category_kind", "category" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_items_low",
                schema: "inventory",
                table: "stock_items",
                columns: new[] { "qty", "min_qty" },
                filter: "active AND qty <= min_qty");

            migrationBuilder.CreateIndex(
                name: "ix_stock_items_name_search",
                schema: "inventory",
                table: "stock_items",
                column: "name_search")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ux_stock_items_material_key",
                schema: "inventory",
                table: "stock_items",
                column: "material_key",
                unique: true,
                filter: "material_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "brin_stock_moves_at",
                schema: "inventory",
                table: "stock_moves",
                column: "at")
                .Annotation("Npgsql:IndexMethod", "brin");

            migrationBuilder.CreateIndex(
                name: "ix_stock_moves_at_id",
                schema: "inventory",
                table: "stock_moves",
                columns: new[] { "at", "id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_stock_moves_item_at",
                schema: "inventory",
                table: "stock_moves",
                columns: new[] { "item_id", "at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_stock_moves_ref",
                schema: "inventory",
                table: "stock_moves",
                column: "ref",
                filter: "ref IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_stock_moves_source",
                schema: "inventory",
                table: "stock_moves",
                column: "source_id",
                filter: "source_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_voucher_lines_item",
                schema: "inventory",
                table: "voucher_lines",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "ix_vouchers_order",
                schema: "inventory",
                table: "vouchers",
                column: "order_id",
                filter: "order_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_vouchers_status_date",
                schema: "inventory",
                table: "vouchers",
                columns: new[] { "status", "voucher_date" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_vouchers_no",
                schema: "inventory",
                table: "vouchers",
                column: "no",
                unique: true);

            // Not in the model (EF cannot express an expression index): the suppliers list, the supplier filter and the reorder grouping read lower(supplier).
            migrationBuilder.Sql("CREATE INDEX ix_stock_items_supplier ON inventory.stock_items (lower(supplier)) WHERE supplier IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_bom_lines_stock_items_stock_item_id",
                schema: "catalog",
                table: "bom_lines",
                column: "stock_item_id",
                principalSchema: "inventory",
                principalTable: "stock_items",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_bom_lines_stock_items_stock_item_id",
                schema: "catalog",
                table: "bom_lines");

            migrationBuilder.DropTable(
                name: "po_lines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "stock_moves",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "voucher_lines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "purchase_orders",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "stock_items",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "vouchers",
                schema: "inventory");
        }
    }
}
