using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DoorUnitDeactivation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "inactive_reason",
                schema: "aftersales",
                table: "door_units",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "inactive_since",
                schema: "aftersales",
                table: "door_units",
                type: "timestamp with time zone",
                nullable: true);

            // No endpoint could switch a door off before this part, but a row changed by hand gets a reason so the check holds.
            migrationBuilder.Sql("UPDATE aftersales.door_units SET inactive_reason = '—', inactive_since = now() WHERE NOT active;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_door_units_inactive",
                schema: "aftersales",
                table: "door_units",
                sql: "(active AND inactive_reason IS NULL AND inactive_since IS NULL) OR (NOT active AND inactive_reason IS NOT NULL AND inactive_since IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_door_units_inactive",
                schema: "aftersales",
                table: "door_units");

            migrationBuilder.DropColumn(
                name: "inactive_reason",
                schema: "aftersales",
                table: "door_units");

            migrationBuilder.DropColumn(
                name: "inactive_since",
                schema: "aftersales",
                table: "door_units");
        }
    }
}
