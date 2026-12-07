using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Quotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sales");

            migrationBuilder.CreateTable(
                name: "quotes",
                schema: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    customer_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    city = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    eta = table.Column<DateOnly>(type: "date", nullable: true),
                    total = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    door_count = table.Column<int>(type: "integer", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    phone_digits = table.Column<string>(type: "text", nullable: true, computedColumnSql: "regexp_replace(phone, '[^0-9]', '', 'g')", stored: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_quotes", x => x.id);
                    table.CheckConstraint("ck_quotes_converted_order", "(status = 'converted') = (order_id IS NOT NULL)");
                    table.CheckConstraint("ck_quotes_customer_name", "char_length(customer_name) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_quotes_door_count", "door_count >= 0");
                    table.CheckConstraint("ck_quotes_phone_digits", "length(phone_digits) >= 8");
                    table.CheckConstraint("ck_quotes_source", "source IN ('configurator','contact')");
                    table.CheckConstraint("ck_quotes_status", "status IN ('new','contacted','converted','lost')");
                    table.CheckConstraint("ck_quotes_total", "total >= 0");
                });

            migrationBuilder.CreateTable(
                name: "quote_lines",
                schema: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_no = table.Column<short>(type: "smallint", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    product_name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    door_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    family = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    width = table.Column<short>(type: "smallint", nullable: false),
                    height = table.Column<short>(type: "smallint", nullable: false),
                    qty = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    accessories_per_door = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    line_total = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_quote_lines", x => x.id);
                    table.CheckConstraint("ck_quote_lines_prices", "unit_price >= 0 AND accessories_per_door >= 0 AND line_total >= 0");
                    table.CheckConstraint("ck_quote_lines_qty", "qty BETWEEN 1 AND 500");
                    table.ForeignKey(
                        name: "fk_quote_lines_quotes_quote_id",
                        column: x => x.quote_id,
                        principalSchema: "sales",
                        principalTable: "quotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "quote_line_accessories",
                schema: "sales",
                columns: table => new
                {
                    quote_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_en = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_quote_line_accessories", x => new { x.quote_line_id, x.code });
                    table.CheckConstraint("ck_quote_line_accessories_price", "price >= 0");
                    table.ForeignKey(
                        name: "fk_quote_line_accessories_quote_line_quote_line_id",
                        column: x => x.quote_line_id,
                        principalSchema: "sales",
                        principalTable: "quote_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_quote_lines_quote_id_line_no",
                schema: "sales",
                table: "quote_lines",
                columns: new[] { "quote_id", "line_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_quotes_created_at",
                schema: "sales",
                table: "quotes",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_quotes_no",
                schema: "sales",
                table: "quotes",
                column: "no",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_quotes_order_id",
                schema: "sales",
                table: "quotes",
                column: "order_id",
                unique: true,
                filter: "order_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_quotes_status_created_at",
                schema: "sales",
                table: "quotes",
                columns: new[] { "status", "created_at" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "quote_line_accessories",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "quote_lines",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "quotes",
                schema: "sales");
        }
    }
}
