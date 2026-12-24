using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224082852_StageEmails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "tracking_msg_delivered",
            schema: "masterdata",
            table: "settings",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "tracking_msg_production",
            schema: "masterdata",
            table: "settings",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<bool>(
            name: "tracking_msg_quality",
            schema: "masterdata",
            table: "settings",
            type: "boolean",
            nullable: false,
            defaultValue: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "tracking_msg_delivered",
            schema: "masterdata",
            table: "settings");

        migrationBuilder.DropColumn(
            name: "tracking_msg_production",
            schema: "masterdata",
            table: "settings");

        migrationBuilder.DropColumn(
            name: "tracking_msg_quality",
            schema: "masterdata",
            table: "settings");
    }
}
