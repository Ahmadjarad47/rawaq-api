using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Messaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_messages_type",
                schema: "outbox",
                table: "messages");

            migrationBuilder.EnsureSchema(
                name: "messaging");

            migrationBuilder.AddColumn<string>(
                name: "customer_message_lang",
                schema: "masterdata",
                table: "settings",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "ar");

            migrationBuilder.AddColumn<short>(
                name: "daily_tasks_hour",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)7);

            migrationBuilder.AddColumn<bool>(
                name: "digest_email",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "digest_enabled",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "daily_job_runs",
                schema: "messaging",
                columns: table => new
                {
                    task_code = table.Column<string>(type: "character varying(41)", maxLength: 41, nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    attempt = table.Column<short>(type: "smallint", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_job_runs", x => new { x.task_code, x.day });
                    table.CheckConstraint("ck_daily_job_runs_status", "status IN ('running','done','failed')");
                });

            migrationBuilder.CreateTable(
                name: "message_templates",
                schema: "messaging",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(41)", maxLength: 41, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    body_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    body_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    email_subject_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    email_subject_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    whatsapp_template_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    variables = table.Column<string[]>(type: "text[]", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    owner_part = table.Column<short>(type: "smallint", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_message_templates", x => x.id);
                    table.UniqueConstraint("ux_message_templates_code", x => x.code);
                    table.CheckConstraint("ck_message_templates_body", "char_length(body_ar) BETWEEN 1 AND 1000 AND char_length(body_en) BETWEEN 1 AND 1000");
                    table.CheckConstraint("ck_message_templates_code", "code ~ '^[a-z][a-z0-9-]{1,40}$'");
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                schema: "messaging",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(41)", maxLength: 41, nullable: false),
                    severity = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    title_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    title_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    body_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    body_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    link = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    subject_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: true),
                    audience_permission = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    audience_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dedupe_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                    table.CheckConstraint("ck_notifications_audience", "audience_permission IS NOT NULL OR audience_user_id IS NOT NULL");
                    table.CheckConstraint("ck_notifications_body", "char_length(body_ar) <= 1000 AND char_length(body_en) <= 1000");
                    table.CheckConstraint("ck_notifications_kind", "kind ~ '^[a-z][a-z0-9-]{1,40}$'");
                    table.CheckConstraint("ck_notifications_link", "link IS NULL OR link LIKE '/admin/%'");
                    table.CheckConstraint("ck_notifications_permission", "audience_permission IS NULL OR audience_permission ~ '^(dashboard|quotes|orders|customers|catalog|contacts|stock|bom|purchasing|vouchers|production|quality|delivery|accounting|assistant|users|setup)[.](view|create|edit|delete|approve|export)$'");
                    table.CheckConstraint("ck_notifications_severity", "severity IN ('info','warn','bad')");
                    table.CheckConstraint("ck_notifications_title", "char_length(title_ar) BETWEEN 1 AND 120 AND char_length(title_en) BETWEEN 1 AND 120");
                    table.ForeignKey(
                        name: "fk_notifications_users_audience_user_id",
                        column: x => x.audience_user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "outbound_messages",
                schema: "messaging",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    template_code = table.Column<string>(type: "character varying(41)", maxLength: 41, nullable: true),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    to_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    to_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    to_phone_digits = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    to_email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    lang = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    channel = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    email_subject = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    subject_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dedupe_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    attempts = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    queued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    queued_by = table.Column<Guid>(type: "uuid", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sent_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbound_messages", x => x.id);
                    table.CheckConstraint("ck_outbound_messages_channel", "channel IN ('manual','whatsapp','email')");
                    table.CheckConstraint("ck_outbound_messages_lang", "lang IN ('ar','en')");
                    table.CheckConstraint("ck_outbound_messages_recipient", "(channel = 'email' AND to_email IS NOT NULL) OR (channel <> 'email' AND to_phone_digits IS NOT NULL)");
                    table.CheckConstraint("ck_outbound_messages_sent", "(status = 'sent') = (sent_at IS NOT NULL)");
                    table.CheckConstraint("ck_outbound_messages_status", "status IN ('queued','sent','failed','cancelled')");
                    table.ForeignKey(
                        name: "fk_outbound_messages_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "crm",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_outbound_messages_message_templates_template_code",
                        column: x => x.template_code,
                        principalSchema: "messaging",
                        principalTable: "message_templates",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_outbound_messages_users_queued_by",
                        column: x => x.queued_by,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_outbound_messages_users_sent_by",
                        column: x => x.sent_by,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "notification_reads",
                schema: "messaging",
                columns: table => new
                {
                    notification_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_reads", x => new { x.notification_id, x.user_id });
                    table.ForeignKey(
                        name: "fk_notification_reads_notifications_notification_id",
                        column: x => x.notification_id,
                        principalSchema: "messaging",
                        principalTable: "notifications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_notification_reads_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_customer_message_lang",
                schema: "masterdata",
                table: "settings",
                sql: "customer_message_lang IN ('ar','en')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_daily_tasks_hour",
                schema: "masterdata",
                table: "settings",
                sql: "daily_tasks_hour BETWEEN 0 AND 23");

            migrationBuilder.AddCheckConstraint(
                name: "ck_messages_type",
                schema: "outbox",
                table: "messages",
                sql: "type IN ('change','activity','session-revoked','notification')");

            migrationBuilder.CreateIndex(
                name: "ix_notification_reads_user",
                schema: "messaging",
                table: "notification_reads",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_created",
                schema: "messaging",
                table: "notifications",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_expires",
                schema: "messaging",
                table: "notifications",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_user_created",
                schema: "messaging",
                table: "notifications",
                columns: new[] { "audience_user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_notifications_dedupe",
                schema: "messaging",
                table: "notifications",
                column: "dedupe_key",
                unique: true,
                filter: "dedupe_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_outbound_messages_customer",
                schema: "messaging",
                table: "outbound_messages",
                columns: new[] { "customer_id", "queued_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_outbound_messages_queued_by",
                schema: "messaging",
                table: "outbound_messages",
                column: "queued_by");

            migrationBuilder.CreateIndex(
                name: "ix_outbound_messages_sent_by",
                schema: "messaging",
                table: "outbound_messages",
                column: "sent_by");

            migrationBuilder.CreateIndex(
                name: "ix_outbound_messages_status",
                schema: "messaging",
                table: "outbound_messages",
                columns: new[] { "status", "queued_at" });

            migrationBuilder.CreateIndex(
                name: "ix_outbound_messages_subject",
                schema: "messaging",
                table: "outbound_messages",
                columns: new[] { "subject_type", "subject_id" });

            migrationBuilder.CreateIndex(
                name: "ix_outbound_messages_template_code",
                schema: "messaging",
                table: "outbound_messages",
                column: "template_code");

            migrationBuilder.CreateIndex(
                name: "ux_outbound_messages_dedupe",
                schema: "messaging",
                table: "outbound_messages",
                column: "dedupe_key",
                unique: true,
                filter: "dedupe_key IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_job_runs",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "notification_reads",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "outbound_messages",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "notifications",
                schema: "messaging");

            migrationBuilder.DropTable(
                name: "message_templates",
                schema: "messaging");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_customer_message_lang",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_daily_tasks_hour",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_messages_type",
                schema: "outbox",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "customer_message_lang",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "daily_tasks_hour",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "digest_email",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "digest_enabled",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.AddCheckConstraint(
                name: "ck_messages_type",
                schema: "outbox",
                table: "messages",
                sql: "type IN ('change','activity','session-revoked')");
        }
    }
}
