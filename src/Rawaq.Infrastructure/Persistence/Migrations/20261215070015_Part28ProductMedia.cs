using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Part28ProductMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "product_media",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    is_cover = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    sort_order = table.Column<short>(type: "smallint", nullable: false),
                    alt_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    alt_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    tint_material = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    original_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    size = table.Column<long>(type: "bigint", nullable: false),
                    width = table.Column<int>(type: "integer", nullable: true),
                    height = table.Column<int>(type: "integer", nullable: true),
                    triangles = table.Column<int>(type: "integer", nullable: true),
                    texture_count = table.Column<int>(type: "integer", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    color_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "door-color"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_media", x => x.id);
                    table.CheckConstraint("ck_product_media_alt", "(alt_ar IS NULL OR char_length(alt_ar) <= 150) AND (alt_en IS NULL OR char_length(alt_en) <= 150)");
                    table.CheckConstraint("ck_product_media_color", "kind = 'photo' OR color IS NULL");
                    table.CheckConstraint("ck_product_media_color_kind", "color_kind = 'door-color'");
                    table.CheckConstraint("ck_product_media_cover", "kind = 'photo' OR NOT is_cover");
                    table.CheckConstraint("ck_product_media_hash", "hash ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_product_media_kind", "kind IN ('photo','model')");
                    table.CheckConstraint("ck_product_media_original_name", "char_length(original_name) BETWEEN 1 AND 200");
                    table.CheckConstraint("ck_product_media_size", "size > 0");
                    table.CheckConstraint("ck_product_media_sort_order", "sort_order BETWEEN 0 AND 99");
                    table.CheckConstraint("ck_product_media_tint_material", "tint_material IS NULL OR (kind = 'model' AND char_length(tint_material) BETWEEN 1 AND 64)");
                    table.ForeignKey(
                        name: "fk_product_media_lookups_color_kind_color",
                        columns: x => new { x.color_kind, x.color },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_media_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "catalog",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_product_media_color_kind_color",
                schema: "catalog",
                table: "product_media",
                columns: new[] { "color_kind", "color" });

            migrationBuilder.CreateIndex(
                name: "ix_product_media_deleted",
                schema: "catalog",
                table: "product_media",
                column: "deleted_at",
                filter: "deleted_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_product_media_product",
                schema: "catalog",
                table: "product_media",
                columns: new[] { "product_id", "sort_order" },
                filter: "deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_product_media_cover",
                schema: "catalog",
                table: "product_media",
                column: "product_id",
                unique: true,
                filter: "is_cover AND deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_product_media_model",
                schema: "catalog",
                table: "product_media",
                column: "product_id",
                unique: true,
                filter: "kind = 'model' AND deleted_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "product_media",
                schema: "catalog");
        }
    }
}
