using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Insights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_orders_receivable",
                schema: "sales",
                table: "orders",
                column: "order_date",
                filter: "status <> 'cancelled' AND due > 0")
                .Annotation("Npgsql:IndexInclude", new[] { "customer_id", "due" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_orders_receivable",
                schema: "sales",
                table: "orders");
        }
    }
}
