using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "tracking_msg_created",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "tracking_msg_installed",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "tracking_msg_ready",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "tracking_msg_scheduled",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "tracking_show_balance",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "tracking_token",
                schema: "sales",
                table: "orders",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "order_stage_events",
                schema: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_stage = table.Column<short>(type: "smallint", nullable: false),
                    to_stage = table.Column<short>(type: "smallint", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_stage_events", x => x.id);
                    table.CheckConstraint("ck_order_stage_events_stages", "from_stage BETWEEN 0 AND 5 AND to_stage BETWEEN 0 AND 5 AND from_stage <> to_stage");
                    table.ForeignKey(
                        name: "fk_order_stage_events_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Part 27 section 7: every order that exists gets its secret tracking link (a random v4 GUID without dashes), and every order past stage 0 one history row from 0 to its stage at its last stage
            // change (no finer history exists for them). No customer message is queued here.
            migrationBuilder.Sql(
                """
                UPDATE sales.orders SET tracking_token = replace(gen_random_uuid()::text, '-', '') WHERE tracking_token IS NULL;
                INSERT INTO sales.order_stage_events (id, order_id, from_stage, to_stage, at)
                SELECT gen_random_uuid(), o.id, 0, o.stage, o.stage_changed_at FROM sales.orders o WHERE o.stage > 0;
                """);

            migrationBuilder.CreateIndex(
                name: "ux_orders_tracking_token",
                schema: "sales",
                table: "orders",
                column: "tracking_token",
                unique: true,
                filter: "tracking_token IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_tracking_token",
                schema: "sales",
                table: "orders",
                sql: "tracking_token IS NULL OR tracking_token ~ '^[0-9a-f]{32}$'");

            migrationBuilder.CreateIndex(
                name: "ix_order_stage_events_order_at",
                schema: "sales",
                table: "order_stage_events",
                columns: new[] { "order_id", "at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_stage_events",
                schema: "sales");

            migrationBuilder.DropIndex(
                name: "ux_orders_tracking_token",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_tracking_token",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "tracking_msg_created",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "tracking_msg_installed",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "tracking_msg_ready",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "tracking_msg_scheduled",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "tracking_show_balance",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "tracking_token",
                schema: "sales",
                table: "orders");
        }
    }
}
