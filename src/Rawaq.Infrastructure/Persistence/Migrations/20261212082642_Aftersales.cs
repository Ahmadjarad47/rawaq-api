using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Aftersales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_user_permission_overrides_perm",
                schema: "identity",
                table: "user_permission_overrides");

            migrationBuilder.DropCheckConstraint(
                name: "ck_role_permissions_perm",
                schema: "identity",
                table: "role_permissions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notifications_permission",
                schema: "messaging",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities");

            migrationBuilder.EnsureSchema(
                name: "aftersales");

            migrationBuilder.AddColumn<short>(
                name: "maintenance_interval_months",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)12);

            migrationBuilder.AddColumn<short>(
                name: "warranty_default_months",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)12);

            migrationBuilder.AddColumn<short>(
                name: "warranty_months",
                schema: "masterdata",
                table: "lookups",
                type: "smallint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "door_units",
                schema: "aftersales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_no = table.Column<short>(type: "smallint", nullable: false),
                    unit_no = table.Column<short>(type: "smallint", nullable: false),
                    code = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    public_token = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    product_name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    family = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    width = table.Column<short>(type: "smallint", nullable: true),
                    height = table.Column<short>(type: "smallint", nullable: true),
                    installed_on = table.Column<DateOnly>(type: "date", nullable: false),
                    installed_by_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    warranty_months = table.Column<short>(type: "smallint", nullable: false),
                    warranty_ends_on = table.Column<DateOnly>(type: "date", nullable: false),
                    next_maintenance_on = table.Column<DateOnly>(type: "date", nullable: true),
                    maintenance_cycles = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_door_units", x => x.id);
                    table.CheckConstraint("ck_door_units_line_unit", "line_no >= 1 AND unit_no >= 1");
                    table.CheckConstraint("ck_door_units_maintenance_cycles", "maintenance_cycles >= 0");
                    table.CheckConstraint("ck_door_units_public_token", "public_token ~ '^[0-9a-f]{32}$'");
                    table.CheckConstraint("ck_door_units_warranty_months", "warranty_months BETWEEN 0 AND 120");
                    table.ForeignKey(
                        name: "fk_door_units_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_door_units_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_door_units_teams_installed_by_team_id",
                        column: x => x.installed_by_team_id,
                        principalSchema: "operations",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_tickets",
                schema: "aftersales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    door_unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    contact_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    visit_date = table.Column<DateOnly>(type: "date", nullable: true),
                    visit_window = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    in_warranty = table.Column<bool>(type: "boolean", nullable: false),
                    charge_amount = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    resolution_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    staff_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    contact_phone_digits = table.Column<string>(type: "text", nullable: true, computedColumnSql: "regexp_replace(contact_phone, '[^0-9]', '', 'g')", stored: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_service_tickets", x => x.id);
                    table.CheckConstraint("ck_service_tickets_charge", "charge_amount IS NULL OR charge_amount >= 0");
                    table.CheckConstraint("ck_service_tickets_charge_warranty", "charge_amount IS NULL OR charge_amount = 0 OR NOT in_warranty");
                    table.CheckConstraint("ck_service_tickets_contact_name", "char_length(contact_name) BETWEEN 2 AND 80");
                    table.CheckConstraint("ck_service_tickets_description", "char_length(description) BETWEEN 10 AND 1000");
                    table.CheckConstraint("ck_service_tickets_resolution_note", "resolution_note IS NULL OR char_length(resolution_note) <= 500");
                    table.CheckConstraint("ck_service_tickets_scheduled", "status <> 'scheduled' OR (visit_date IS NOT NULL AND visit_window IS NOT NULL AND team_id IS NOT NULL)");
                    table.CheckConstraint("ck_service_tickets_source", "source IN ('public','staff')");
                    table.CheckConstraint("ck_service_tickets_staff_note", "staff_note IS NULL OR char_length(staff_note) <= 500");
                    table.CheckConstraint("ck_service_tickets_status", "status IN ('open','scheduled','done','closed','cancelled')");
                    table.CheckConstraint("ck_service_tickets_visit_window", "visit_window IS NULL OR visit_window IN ('am','pm')");
                    table.ForeignKey(
                        name: "fk_service_tickets_door_units_door_unit_id",
                        column: x => x.door_unit_id,
                        principalSchema: "aftersales",
                        principalTable: "door_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_service_tickets_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "sales",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_service_tickets_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "operations",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_permission_overrides_perm",
                schema: "identity",
                table: "user_permission_overrides",
                sql: "perm ~ '^(dashboard|quotes|orders|customers|catalog|contacts|stock|bom|purchasing|vouchers|production|quality|delivery|accounting|assistant|users|setup|aftersales)[.](view|create|edit|delete|approve|export)$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_maintenance_interval_months",
                schema: "masterdata",
                table: "settings",
                sql: "maintenance_interval_months BETWEEN 0 AND 60");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_warranty_default_months",
                schema: "masterdata",
                table: "settings",
                sql: "warranty_default_months BETWEEN 0 AND 120");

            migrationBuilder.AddCheckConstraint(
                name: "ck_role_permissions_perm",
                schema: "identity",
                table: "role_permissions",
                sql: "perm ~ '^(dashboard|quotes|orders|customers|catalog|contacts|stock|bom|purchasing|vouchers|production|quality|delivery|accounting|assistant|users|setup|aftersales)[.](view|create|edit|delete|approve|export)$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_permission",
                schema: "messaging",
                table: "notifications",
                sql: "audience_permission IS NULL OR audience_permission ~ '^(dashboard|quotes|orders|customers|catalog|contacts|stock|bom|purchasing|vouchers|production|quality|delivery|accounting|assistant|users|setup|aftersales)[.](view|create|edit|delete|approve|export)$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_lookups_warranty_months",
                schema: "masterdata",
                table: "lookups",
                sql: "warranty_months IS NULL OR (kind = 'door-family' AND warranty_months BETWEEN 0 AND 120)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities",
                sql: "kind IN ('order','stage','payment','quote','customer','stock','production','quality','delivery','survey','project','service')");

            migrationBuilder.CreateIndex(
                name: "ix_door_units_next_maintenance",
                schema: "aftersales",
                table: "door_units",
                column: "next_maintenance_on",
                filter: "active AND next_maintenance_on IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_door_units_order",
                schema: "aftersales",
                table: "door_units",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_door_units_product",
                schema: "aftersales",
                table: "door_units",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ix_door_units_team_installed",
                schema: "aftersales",
                table: "door_units",
                columns: new[] { "installed_by_team_id", "installed_on" });

            migrationBuilder.CreateIndex(
                name: "ux_door_units_code",
                schema: "aftersales",
                table: "door_units",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_door_units_order_line_unit",
                schema: "aftersales",
                table: "door_units",
                columns: new[] { "order_id", "line_no", "unit_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_door_units_public_token",
                schema: "aftersales",
                table: "door_units",
                column: "public_token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_service_tickets_created",
                schema: "aftersales",
                table: "service_tickets",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_service_tickets_order",
                schema: "aftersales",
                table: "service_tickets",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_service_tickets_status_visit",
                schema: "aftersales",
                table: "service_tickets",
                columns: new[] { "status", "visit_date" });

            migrationBuilder.CreateIndex(
                name: "ix_service_tickets_team_visit",
                schema: "aftersales",
                table: "service_tickets",
                columns: new[] { "team_id", "visit_date" });

            migrationBuilder.CreateIndex(
                name: "ux_service_tickets_live_door",
                schema: "aftersales",
                table: "service_tickets",
                column: "door_unit_id",
                unique: true,
                filter: "status IN ('open','scheduled') AND door_unit_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_service_tickets_no",
                schema: "aftersales",
                table: "service_tickets",
                column: "no",
                unique: true);

            // Spec 19 section 7: every order that is already at the Installed stage (5) gets its door units (one per door of every line), so the old orders keep their warranty and stickers.
            // The install day is the Kuwait day the order reached stage 5; the team is the one of its last done installation job; the warranty is the family's months or the default of the settings.
            migrationBuilder.Sql(
                """
                INSERT INTO aftersales.door_units (
                    id, order_id, line_no, unit_no, code, public_token, product_id, product_name_ar, product_name_en, family, color, width, height,
                    installed_on, installed_by_team_id, warranty_months, warranty_ends_on, next_maintenance_on, maintenance_cycles, active, created_at)
                SELECT
                    gen_random_uuid(), o.id, i.line_no, u.n, o.order_no || '-' || i.line_no || '-' || u.n, replace(gen_random_uuid()::text, '-', ''),
                    i.product_id, p.name, p.name_en, p.family, i.color, i.width, i.height,
                    inst.day,
                    (SELECT j.team_id FROM operations.jobs j WHERE j.order_id = o.id AND j.kind = 'installation' AND j.status = 'done' ORDER BY j.completed_at DESC NULLS LAST LIMIT 1),
                    w.months,
                    (inst.day + make_interval(months => w.months))::date,
                    CASE WHEN COALESCE(s.maintenance_interval_months, 12) > 0 THEN (inst.day + make_interval(months => COALESCE(s.maintenance_interval_months, 12)))::date END,
                    0, true, now()
                FROM sales.orders o
                JOIN sales.order_items i ON i.order_id = o.id
                JOIN catalog.products p ON p.id = i.product_id
                LEFT JOIN masterdata.settings s ON true
                CROSS JOIN LATERAL generate_series(1, i.qty) AS u(n)
                CROSS JOIN LATERAL (SELECT (o.stage_changed_at AT TIME ZONE 'Asia/Kuwait')::date AS day) AS inst
                CROSS JOIN LATERAL (
                    SELECT COALESCE((SELECT l.warranty_months FROM masterdata.lookups l WHERE l.kind = 'door-family' AND l.code = p.family), COALESCE(s.warranty_default_months, 12))::int AS months) AS w
                WHERE o.stage = 5
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "service_tickets",
                schema: "aftersales");

            migrationBuilder.DropTable(
                name: "door_units",
                schema: "aftersales");

            migrationBuilder.DropCheckConstraint(
                name: "ck_user_permission_overrides_perm",
                schema: "identity",
                table: "user_permission_overrides");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_maintenance_interval_months",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_warranty_default_months",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_role_permissions_perm",
                schema: "identity",
                table: "role_permissions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notifications_permission",
                schema: "messaging",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_lookups_warranty_months",
                schema: "masterdata",
                table: "lookups");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities");

            migrationBuilder.DropColumn(
                name: "maintenance_interval_months",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "warranty_default_months",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "warranty_months",
                schema: "masterdata",
                table: "lookups");

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_permission_overrides_perm",
                schema: "identity",
                table: "user_permission_overrides",
                sql: "perm ~ '^(dashboard|quotes|orders|customers|catalog|contacts|stock|bom|purchasing|vouchers|production|quality|delivery|accounting|assistant|users|setup)[.](view|create|edit|delete|approve|export)$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_role_permissions_perm",
                schema: "identity",
                table: "role_permissions",
                sql: "perm ~ '^(dashboard|quotes|orders|customers|catalog|contacts|stock|bom|purchasing|vouchers|production|quality|delivery|accounting|assistant|users|setup)[.](view|create|edit|delete|approve|export)$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_permission",
                schema: "messaging",
                table: "notifications",
                sql: "audience_permission IS NULL OR audience_permission ~ '^(dashboard|quotes|orders|customers|catalog|contacts|stock|bom|purchasing|vouchers|production|quality|delivery|accounting|assistant|users|setup)[.](view|create|edit|delete|approve|export)$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_kind",
                schema: "crm",
                table: "activities",
                sql: "kind IN ('order','stage','payment','quote','customer','stock','production','quality','delivery','survey','project')");
        }
    }
}
