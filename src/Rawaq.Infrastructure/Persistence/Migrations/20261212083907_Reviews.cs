using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Reviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "google_review_url",
                schema: "masterdata",
                table: "settings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "review_link_valid_days",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)60);

            migrationBuilder.AddColumn<short>(
                name: "review_request_delay_days",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddColumn<bool>(
                name: "review_requests_enabled",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "reviews",
                schema: "aftersales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    public_token = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    installed_on = table.Column<DateOnly>(type: "date", nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    request_count = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    expires_on = table.Column<DateOnly>(type: "date", nullable: true),
                    rating = table.Column<short>(type: "smallint", nullable: true),
                    comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    display_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    consent_publish = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    city = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    family = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    moderated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    moderated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    moderation_note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reviews", x => x.id);
                    table.CheckConstraint("ck_reviews_approved_consent", "status <> 'approved' OR consent_publish");
                    table.CheckConstraint("ck_reviews_comment", "comment IS NULL OR char_length(comment) <= 1000");
                    table.CheckConstraint("ck_reviews_display_name", "display_name IS NULL OR char_length(display_name) <= 60");
                    table.CheckConstraint("ck_reviews_moderation_note", "moderation_note IS NULL OR char_length(moderation_note) <= 300");
                    table.CheckConstraint("ck_reviews_public_token", "public_token ~ '^[0-9a-f]{32}$'");
                    table.CheckConstraint("ck_reviews_rating", "rating IS NULL OR rating BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_reviews_request_count", "request_count BETWEEN 0 AND 3");
                    table.CheckConstraint("ck_reviews_status", "status IN ('pending','requested','submitted','approved','hidden')");
                    table.CheckConstraint("ck_reviews_submitted", "(status IN ('submitted','approved','hidden')) = (rating IS NOT NULL AND submitted_at IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_reviews_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reviews_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "operations",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_google_review_url",
                schema: "masterdata",
                table: "settings",
                sql: "google_review_url IS NULL OR (google_review_url LIKE 'https://%' AND char_length(google_review_url) <= 300)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_review_link_valid_days",
                schema: "masterdata",
                table: "settings",
                sql: "review_link_valid_days BETWEEN 7 AND 180");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_review_request_delay_days",
                schema: "masterdata",
                table: "settings",
                sql: "review_request_delay_days BETWEEN 0 AND 14");

            migrationBuilder.CreateIndex(
                name: "ix_reviews_approved",
                schema: "aftersales",
                table: "reviews",
                column: "submitted_at",
                descending: new bool[0],
                filter: "status = 'approved'");

            migrationBuilder.CreateIndex(
                name: "ix_reviews_pending",
                schema: "aftersales",
                table: "reviews",
                column: "installed_on",
                filter: "status = 'pending'");

            migrationBuilder.CreateIndex(
                name: "ix_reviews_status_submitted",
                schema: "aftersales",
                table: "reviews",
                columns: new[] { "status", "submitted_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_reviews_team_submitted",
                schema: "aftersales",
                table: "reviews",
                columns: new[] { "team_id", "submitted_at" });

            migrationBuilder.CreateIndex(
                name: "ux_reviews_order",
                schema: "aftersales",
                table: "reviews",
                column: "order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_reviews_public_token",
                schema: "aftersales",
                table: "reviews",
                column: "public_token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reviews",
                schema: "aftersales");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_google_review_url",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_review_link_valid_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_review_request_delay_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "google_review_url",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "review_link_valid_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "review_request_delay_days",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "review_requests_enabled",
                schema: "masterdata",
                table: "settings");
        }
    }
}
