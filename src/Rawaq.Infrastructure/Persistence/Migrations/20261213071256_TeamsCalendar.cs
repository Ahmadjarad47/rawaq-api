using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TeamsCalendar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "daily_capacity",
                schema: "operations",
                table: "teams",
                type: "smallint",
                nullable: false,
                defaultValue: (short)4);

            migrationBuilder.AddColumn<Guid>(
                name: "user_id",
                schema: "operations",
                table: "team_members",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "holidays",
                schema: "operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_en = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_holidays", x => x.id);
                    table.CheckConstraint("ck_holidays_name", "char_length(name) BETWEEN 1 AND 80");
                    table.CheckConstraint("ck_holidays_name_en", "name_en IS NULL OR char_length(name_en) <= 80");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_teams_daily_capacity",
                schema: "operations",
                table: "teams",
                sql: "daily_capacity BETWEEN 1 AND 20");

            migrationBuilder.CreateIndex(
                name: "ix_team_members_user",
                schema: "operations",
                table: "team_members",
                column: "user_id",
                filter: "user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_holidays_day",
                schema: "operations",
                table: "holidays",
                column: "day",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_team_members_users_user_id",
                schema: "operations",
                table: "team_members",
                column: "user_id",
                principalSchema: "identity",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_team_members_users_user_id",
                schema: "operations",
                table: "team_members");

            migrationBuilder.DropTable(
                name: "holidays",
                schema: "operations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_teams_daily_capacity",
                schema: "operations",
                table: "teams");

            migrationBuilder.DropIndex(
                name: "ix_team_members_user",
                schema: "operations",
                table: "team_members");

            migrationBuilder.DropColumn(
                name: "daily_capacity",
                schema: "operations",
                table: "teams");

            migrationBuilder.DropColumn(
                name: "user_id",
                schema: "operations",
                table: "team_members");
        }
    }
}
