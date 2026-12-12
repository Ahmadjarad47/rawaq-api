using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuoteFollowUp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_lookups_kind",
                schema: "masterdata",
                table: "lookups");

            migrationBuilder.AddColumn<short>(
                name: "quote_expiring_days",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)3);

            migrationBuilder.AddColumn<short>(
                name: "quote_followup_days",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)2);

            migrationBuilder.AddColumn<short>(
                name: "quote_reminder_max",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)2);

            migrationBuilder.AddColumn<short>(
                name: "quote_valid_days",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)14);

            migrationBuilder.AddColumn<DateOnly>(
                name: "follow_up_at",
                schema: "sales",
                table: "quotes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_contact_at",
                schema: "sales",
                table: "quotes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lost_note",
                schema: "sales",
                table: "quotes",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lost_reason",
                schema: "sales",
                table: "quotes",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "reminders_sent",
                schema: "sales",
                table: "quotes",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "valid_until",
                schema: "sales",
                table: "quotes",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            // Spec 22 section 2: the quotes that exist get a validity of 14 days and (the open ones only) a follow-up after 2 days, counted from their creation day in Kuwait.
            migrationBuilder.Sql(
                """
                UPDATE sales.quotes
                SET valid_until = (created_at AT TIME ZONE 'Asia/Kuwait')::date + 14,
                    follow_up_at = CASE WHEN status IN ('new', 'contacted') THEN (created_at AT TIME ZONE 'Asia/Kuwait')::date + 2 END;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_quote_expiring_days",
                schema: "masterdata",
                table: "settings",
                sql: "quote_expiring_days BETWEEN 0 AND 14");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_quote_followup_days",
                schema: "masterdata",
                table: "settings",
                sql: "quote_followup_days BETWEEN 1 AND 30");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_quote_reminder_max",
                schema: "masterdata",
                table: "settings",
                sql: "quote_reminder_max BETWEEN 0 AND 5");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_quote_valid_days",
                schema: "masterdata",
                table: "settings",
                sql: "quote_valid_days BETWEEN 1 AND 90");

            migrationBuilder.CreateIndex(
                name: "ix_quotes_follow_up",
                schema: "sales",
                table: "quotes",
                column: "follow_up_at",
                filter: "status IN ('new','contacted')");

            migrationBuilder.CreateIndex(
                name: "ix_quotes_valid_until",
                schema: "sales",
                table: "quotes",
                column: "valid_until",
                filter: "status IN ('new','contacted')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_quotes_follow_up",
                schema: "sales",
                table: "quotes",
                sql: "follow_up_at IS NULL OR status IN ('new','contacted')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_quotes_lost_note",
                schema: "sales",
                table: "quotes",
                sql: "lost_note IS NULL OR char_length(lost_note) <= 300");

            migrationBuilder.AddCheckConstraint(
                name: "ck_quotes_lost_reason",
                schema: "sales",
                table: "quotes",
                sql: "lost_reason IS NULL OR status = 'lost'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_quotes_reminders_sent",
                schema: "sales",
                table: "quotes",
                sql: "reminders_sent >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_lookups_kind",
                schema: "masterdata",
                table: "lookups",
                sql: "kind IN ('door-type','door-family','door-color','accessory','customer-type','stock-category','defect-category','check-item','sector','lost-reason')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_quote_expiring_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_quote_followup_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_quote_reminder_max",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_quote_valid_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropIndex(
                name: "ix_quotes_follow_up",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropIndex(
                name: "ix_quotes_valid_until",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_quotes_follow_up",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_quotes_lost_note",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_quotes_lost_reason",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_quotes_reminders_sent",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_lookups_kind",
                schema: "masterdata",
                table: "lookups");

            migrationBuilder.DropColumn(
                name: "quote_expiring_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "quote_followup_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "quote_reminder_max",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "quote_valid_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "follow_up_at",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropColumn(
                name: "last_contact_at",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropColumn(
                name: "lost_note",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropColumn(
                name: "lost_reason",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropColumn(
                name: "reminders_sent",
                schema: "sales",
                table: "quotes");

            migrationBuilder.DropColumn(
                name: "valid_until",
                schema: "sales",
                table: "quotes");

            migrationBuilder.AddCheckConstraint(
                name: "ck_lookups_kind",
                schema: "masterdata",
                table: "lookups",
                sql: "kind IN ('door-type','door-family','door-color','accessory','customer-type','stock-category','defect-category','check-item','sector')");
        }
    }
}
