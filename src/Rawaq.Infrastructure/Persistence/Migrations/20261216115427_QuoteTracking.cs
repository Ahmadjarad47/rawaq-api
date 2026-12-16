using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuoteTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "tracking_token",
                schema: "sales",
                table: "quotes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            // The quotes already there: a converted one shares its order's key, every other one gets a fresh key (as Quote.Create does).
            migrationBuilder.Sql("""
                UPDATE sales.quotes q SET tracking_token = o.tracking_token
                FROM sales.orders o WHERE q.order_id = o.id AND q.status = 'converted';
                UPDATE sales.quotes SET tracking_token = replace(gen_random_uuid()::text, '-', '')
                WHERE status <> 'converted';
                """);

            migrationBuilder.CreateIndex(
                name: "ux_quotes_tracking_token",
                schema: "sales",
                table: "quotes",
                column: "tracking_token",
                unique: true,
                filter: "tracking_token IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_quotes_tracking_token",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropColumn(
                name: "tracking_token",
                schema: "sales",
                table: "quotes");
        }
    }
}
