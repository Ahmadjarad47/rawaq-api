using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Files : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "files");

            migrationBuilder.AddColumn<short>(
                name: "public_photo_limit",
                schema: "masterdata",
                table: "settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)5);

            migrationBuilder.AddColumn<bool>(
                name: "require_delivery_signature",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "require_installation_signature",
                schema: "masterdata",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "attachments",
                schema: "files",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    source = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    original_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    content_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    size = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    thumbnail_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    width = table.Column<int>(type: "integer", nullable: true),
                    height = table.Column<int>(type: "integer", nullable: true),
                    caption = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    signer_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    signer_role = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    signed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attachments", x => x.id);
                    table.CheckConstraint("ck_attachments_content_type", "content_type IN ('image/jpeg','image/png','application/pdf')");
                    table.CheckConstraint("ck_attachments_kind", "kind IN ('photo','document','signature')");
                    table.CheckConstraint("ck_attachments_original_name", "char_length(original_name) BETWEEN 1 AND 200");
                    table.CheckConstraint("ck_attachments_owner_type", "owner_type IN ('order','job','service-ticket','door-unit','survey','survey-opening','review','customer','quote','contract-project')");
                    table.CheckConstraint("ck_attachments_public_photo", "source = 'staff' OR kind = 'photo'");
                    table.CheckConstraint("ck_attachments_sha256", "sha256 ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_attachments_signature", "(kind = 'signature') = (signer_name IS NOT NULL AND signer_role IS NOT NULL AND signed_at IS NOT NULL)");
                    table.CheckConstraint("ck_attachments_signature_png", "kind <> 'signature' OR content_type = 'image/png'");
                    table.CheckConstraint("ck_attachments_signer_name", "signer_name IS NULL OR char_length(signer_name) BETWEEN 2 AND 80");
                    table.CheckConstraint("ck_attachments_signer_role", "signer_role IS NULL OR signer_role IN ('customer','technician','storekeeper')");
                    table.CheckConstraint("ck_attachments_size", "size > 0");
                    table.CheckConstraint("ck_attachments_source", "source IN ('staff','public')");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_public_photo_limit",
                schema: "masterdata",
                table: "settings",
                sql: "public_photo_limit BETWEEN 0 AND 10");

            migrationBuilder.CreateIndex(
                name: "ix_attachments_deleted",
                schema: "files",
                table: "attachments",
                column: "deleted_at",
                filter: "deleted_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_attachments_owner",
                schema: "files",
                table: "attachments",
                columns: new[] { "owner_type", "owner_id", "created_at" },
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_attachments_storage_key",
                schema: "files",
                table: "attachments",
                column: "storage_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attachments",
                schema: "files");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_public_photo_limit",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "public_photo_limit",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "require_delivery_signature",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "require_installation_signature",
                schema: "masterdata",
                table: "settings");
        }
    }
}
