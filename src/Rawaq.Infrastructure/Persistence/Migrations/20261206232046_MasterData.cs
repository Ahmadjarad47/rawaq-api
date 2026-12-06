using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MasterData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "masterdata");

            migrationBuilder.CreateTable(
                name: "lookups",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_en = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    material = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    shape = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    hex = table.Column<string>(type: "character(7)", nullable: true),
                    price = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    acc_kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    glass_only = table.Column<bool>(type: "boolean", nullable: true),
                    default_on = table.Column<bool>(type: "boolean", nullable: true),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    door_types = table.Column<string[]>(type: "text[]", nullable: true),
                    icon = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    desc_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    desc_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    category_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "defect-category"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lookups", x => x.id);
                    table.UniqueConstraint("ak_lookups_kind_code", x => new { x.kind, x.code });
                    table.CheckConstraint("ck_lookups_acc_kind", "acc_kind IS NULL OR acc_kind IN ('handle','lock','hinges','frame','glass','other')");
                    table.CheckConstraint("ck_lookups_accessory_fields", "kind <> 'accessory' OR (price IS NOT NULL AND acc_kind IS NOT NULL)");
                    table.CheckConstraint("ck_lookups_category_kind", "category_kind = 'defect-category'");
                    table.CheckConstraint("ck_lookups_check_item_category", "kind <> 'check-item' OR category IS NOT NULL");
                    table.CheckConstraint("ck_lookups_code", "code ~ '^[A-Za-z0-9][A-Za-z0-9_-]*$' AND char_length(code) <= 40");
                    table.CheckConstraint("ck_lookups_door_color_hex", "kind <> 'door-color' OR hex IS NOT NULL");
                    table.CheckConstraint("ck_lookups_door_family_shape", "kind <> 'door-family' OR shape IS NOT NULL");
                    table.CheckConstraint("ck_lookups_door_type_material", "kind <> 'door-type' OR material IS NOT NULL");
                    table.CheckConstraint("ck_lookups_hex", "hex IS NULL OR hex ~ '^#[0-9A-Fa-f]{6}$'");
                    table.CheckConstraint("ck_lookups_kind", "kind IN ('door-type','door-family','door-color','accessory','customer-type','stock-category','defect-category','check-item','sector')");
                    table.CheckConstraint("ck_lookups_material", "material IS NULL OR material IN ('PVC','WPVC')");
                    table.CheckConstraint("ck_lookups_name_ar", "char_length(name_ar) BETWEEN 1 AND 80");
                    table.CheckConstraint("ck_lookups_name_en", "char_length(name_en) <= 80");
                    table.CheckConstraint("ck_lookups_price", "price IS NULL OR price >= 0");
                    table.CheckConstraint("ck_lookups_shape", "shape IS NULL OR shape IN ('plain','engraved','modern','decorative','concealed','sliding','luxury','glass')");
                    table.CheckConstraint("ck_lookups_sort_order", "sort_order >= 0");
                    table.ForeignKey(
                        name: "fk_lookups_lookups_category_kind_category",
                        columns: x => new { x.category_kind, x.category },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "settings",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    min_w = table.Column<int>(type: "integer", nullable: false),
                    max_w = table.Column<int>(type: "integer", nullable: false),
                    min_h = table.Column<int>(type: "integer", nullable: false),
                    max_h = table.Column<int>(type: "integer", nullable: false),
                    presets = table.Column<string>(type: "jsonb", nullable: false),
                    contact_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    contact_whatsapp = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    contact_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    working_days = table.Column<short[]>(type: "smallint[]", nullable: false),
                    hours_per_day = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_settings", x => x.id);
                    table.CheckConstraint("ck_settings_contact_phone", "char_length(contact_phone) BETWEEN 5 AND 30");
                    table.CheckConstraint("ck_settings_contact_whatsapp", "contact_whatsapp ~ '^[0-9]{8,15}$'");
                    table.CheckConstraint("ck_settings_hours_per_day", "hours_per_day BETWEEN 1 AND 24");
                    table.CheckConstraint("ck_settings_presets", "jsonb_typeof(presets) = 'array' AND jsonb_array_length(presets) <= 20");
                    table.CheckConstraint("ck_settings_singleton", "id = '00000000-0000-7000-8000-000000000001'");
                    table.CheckConstraint("ck_settings_sizes", "min_w > 0 AND min_h > 0 AND min_w < max_w AND min_h < max_h");
                    table.CheckConstraint("ck_settings_working_days", "cardinality(working_days) BETWEEN 1 AND 7 AND working_days <@ ARRAY[0,1,2,3,4,5,6]::smallint[]");
                });

            migrationBuilder.CreateTable(
                name: "site_projects",
                schema: "masterdata",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sector = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    city_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    city_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    doors = table.Column<int>(type: "integer", nullable: false),
                    year = table.Column<short>(type: "smallint", nullable: false),
                    family = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    color_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "door-color"),
                    family_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "door-family"),
                    sector_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "sector"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_site_projects", x => x.id);
                    table.CheckConstraint("ck_site_projects_cities", "char_length(city_ar) BETWEEN 1 AND 120 AND char_length(city_en) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_site_projects_color_kind", "color_kind = 'door-color'");
                    table.CheckConstraint("ck_site_projects_doors", "doors > 0");
                    table.CheckConstraint("ck_site_projects_family_kind", "family_kind = 'door-family'");
                    table.CheckConstraint("ck_site_projects_names", "char_length(name_ar) BETWEEN 1 AND 120 AND char_length(name_en) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_site_projects_sector_kind", "sector_kind = 'sector'");
                    table.CheckConstraint("ck_site_projects_sort_order", "sort_order >= 0");
                    table.CheckConstraint("ck_site_projects_year", "year BETWEEN 2000 AND 2100");
                    table.ForeignKey(
                        name: "fk_site_projects_lookups_color_kind_color",
                        columns: x => new { x.color_kind, x.color },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_site_projects_lookups_family_kind_family",
                        columns: x => new { x.family_kind, x.family },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_site_projects_lookups_sector_kind_sector",
                        columns: x => new { x.sector_kind, x.sector },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_lookups_category_kind_category",
                schema: "masterdata",
                table: "lookups",
                columns: new[] { "category_kind", "category" },
                filter: "kind = 'check-item'");

            migrationBuilder.CreateIndex(
                name: "ix_site_projects_color_kind_color",
                schema: "masterdata",
                table: "site_projects",
                columns: new[] { "color_kind", "color" });

            migrationBuilder.CreateIndex(
                name: "ix_site_projects_family_kind_family",
                schema: "masterdata",
                table: "site_projects",
                columns: new[] { "family_kind", "family" });

            migrationBuilder.CreateIndex(
                name: "ix_site_projects_sector_kind_sector",
                schema: "masterdata",
                table: "site_projects",
                columns: new[] { "sector_kind", "sector" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "settings",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "site_projects",
                schema: "masterdata");

            migrationBuilder.DropTable(
                name: "lookups",
                schema: "masterdata");
        }
    }
}
