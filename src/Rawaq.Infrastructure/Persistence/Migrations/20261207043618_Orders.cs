using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Orders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "orders",
                schema: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_no = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    site = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    stage = table.Column<short>(type: "smallint", nullable: false),
                    order_date = table.Column<DateOnly>(type: "date", nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    total = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    paid = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    door_count = table.Column<int>(type: "integer", nullable: false),
                    stage_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    due = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false, computedColumnSql: "total - paid", stored: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orders", x => x.id);
                    table.CheckConstraint("ck_orders_due_date", "due_date >= order_date");
                    table.CheckConstraint("ck_orders_site", "char_length(site) BETWEEN 1 AND 150");
                    table.CheckConstraint("ck_orders_stage", "stage BETWEEN 0 AND 5");
                    table.CheckConstraint("ck_orders_status", "status IN ('pending','in-progress','completed','cancelled')");
                    table.CheckConstraint("ck_orders_status_stage", "(status <> 'pending' OR stage = 0) AND (status <> 'completed' OR stage = 5) AND (stage <> 5 OR status IN ('completed','cancelled'))");
                    table.CheckConstraint("ck_orders_totals", "total >= 0 AND paid >= 0 AND paid <= total AND door_count >= 0");
                    table.ForeignKey(
                        name: "fk_orders_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "crm",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_items",
                schema: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_no = table.Column<short>(type: "smallint", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    width = table.Column<short>(type: "smallint", nullable: true),
                    height = table.Column<short>(type: "smallint", nullable: true),
                    qty = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    color_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "door-color"),
                    line_total = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false, computedColumnSql: "qty * unit_price", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_items", x => x.id);
                    table.CheckConstraint("ck_order_items_color_kind", "color_kind = 'door-color'");
                    table.CheckConstraint("ck_order_items_qty", "qty BETWEEN 1 AND 10000");
                    table.CheckConstraint("ck_order_items_size", "(width IS NULL OR width BETWEEN 1 AND 1000) AND (height IS NULL OR height BETWEEN 1 AND 1000)");
                    table.CheckConstraint("ck_order_items_unit_price", "unit_price >= 0");
                    table.ForeignKey(
                        name: "fk_order_items_lookups_color_kind_color",
                        columns: x => new { x.color_kind, x.color },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_order_items_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_order_items_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_payments",
                schema: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    paid_on = table.Column<DateOnly>(type: "date", nullable: false),
                    method = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_payments", x => x.id);
                    table.CheckConstraint("ck_order_payments_amount", "amount > 0");
                    table.CheckConstraint("ck_order_payments_method", "method IN ('cash','knet','transfer','cheque')");
                    table.ForeignKey(
                        name: "fk_order_payments_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_order_items_color_kind_color",
                schema: "sales",
                table: "order_items",
                columns: new[] { "color_kind", "color" });

            migrationBuilder.CreateIndex(
                name: "ix_order_items_order_id_line_no",
                schema: "sales",
                table: "order_items",
                columns: new[] { "order_id", "line_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_order_items_product_id",
                schema: "sales",
                table: "order_items",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_order_payments_order_id_paid_on",
                schema: "sales",
                table: "order_payments",
                columns: new[] { "order_id", "paid_on" });

            migrationBuilder.CreateIndex(
                name: "ix_order_payments_paid_on",
                schema: "sales",
                table: "order_payments",
                column: "paid_on");

            migrationBuilder.CreateIndex(
                name: "ix_orders_customer_id_order_date",
                schema: "sales",
                table: "orders",
                columns: new[] { "customer_id", "order_date" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_orders_order_date_order_no",
                schema: "sales",
                table: "orders",
                columns: new[] { "order_date", "order_no" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_orders_order_no",
                schema: "sales",
                table: "orders",
                column: "order_no",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_status_due_date",
                schema: "sales",
                table: "orders",
                columns: new[] { "status", "due_date" },
                filter: "status IN ('pending','in-progress')");

            migrationBuilder.CreateIndex(
                name: "ix_orders_status_stage",
                schema: "sales",
                table: "orders",
                columns: new[] { "status", "stage" });

            // The index the model cannot express (spec 06 section 2.4): the text search on the number and the site. The list query writes the same expression.
            migrationBuilder.Sql("CREATE INDEX ix_orders_search_trgm ON sales.orders USING gin ((lower(order_no || ' ' || site)) gin_trgm_ops)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_items",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "order_payments",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "orders",
                schema: "sales");
        }
    }
}
