using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Crm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "crm");

            migrationBuilder.CreateTable(
                name: "activities",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    kind = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    text = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    text_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    @ref = table.Column<string>(name: "ref", type: "character varying(40)", maxLength: 40, nullable: true),
                    topic = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_activities", x => x.id);
                    table.CheckConstraint("ck_activities_kind", "kind IN ('order','stage','payment','quote','customer','stock','production','quality','delivery')");
                    table.CheckConstraint("ck_activities_text", "char_length(text) <= 300");
                    table.ForeignKey(
                        name: "fk_activities_users_actor_id",
                        column: x => x.actor_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "contacts",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    role = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    company = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    name_search = table.Column<string>(type: "text", nullable: true, computedColumnSql: "translate(lower(name), 'أإآٱىة', 'اااايه')", stored: true),
                    phone_digits = table.Column<string>(type: "text", nullable: true, computedColumnSql: "regexp_replace(phone, '[^0-9]', '', 'g')", stored: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contacts", x => x.id);
                    table.CheckConstraint("ck_contacts_name", "char_length(name) BETWEEN 1 AND 120");
                    table.CheckConstraint("ck_contacts_phone_digits", "length(phone_digits) >= 7");
                });

            migrationBuilder.CreateTable(
                name: "customers",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    city = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "active"),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    name_search = table.Column<string>(type: "text", nullable: true, computedColumnSql: "translate(lower(name), 'أإآٱىة', 'اااايه')", stored: true),
                    phone_digits = table.Column<string>(type: "text", nullable: true, computedColumnSql: "regexp_replace(phone, '[^0-9]', '', 'g')", stored: true),
                    type_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "customer-type"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customers", x => x.id);
                    table.CheckConstraint("ck_customers_name", "char_length(name) BETWEEN 1 AND 150");
                    table.CheckConstraint("ck_customers_phone_digits", "length(phone_digits) >= 7");
                    table.CheckConstraint("ck_customers_status", "status IN ('active','inactive')");
                    table.CheckConstraint("ck_customers_type_kind", "type_kind = 'customer-type'");
                    table.ForeignKey(
                        name: "fk_customers_lookups_type_kind_type",
                        columns: x => new { x.type_kind, x.type },
                        principalSchema: "masterdata",
                        principalTable: "lookups",
                        principalColumns: new[] { "kind", "code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_activities_actor_id",
                schema: "crm",
                table: "activities",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_activities_at_id",
                schema: "crm",
                table: "activities",
                columns: new[] { "at", "id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ix_activities_kind_at",
                schema: "crm",
                table: "activities",
                columns: new[] { "kind", "at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_contacts_name",
                schema: "crm",
                table: "contacts",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_name_search",
                schema: "crm",
                table: "contacts",
                column: "name_search")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_contacts_phone_digits",
                schema: "crm",
                table: "contacts",
                column: "phone_digits")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_customers_name_search",
                schema: "crm",
                table: "customers",
                column: "name_search")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_customers_phone_digits",
                schema: "crm",
                table: "customers",
                column: "phone_digits")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_customers_status_name",
                schema: "crm",
                table: "customers",
                columns: new[] { "status", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_customers_type",
                schema: "crm",
                table: "customers",
                column: "type");

            migrationBuilder.CreateIndex(
                name: "ix_customers_type_kind_type",
                schema: "crm",
                table: "customers",
                columns: new[] { "type_kind", "type" });

            // Indexes the model cannot express (spec 04 section 2.4): the exact phone match of the quote conversion, and the city + e-mail
            // expression that keeps the third branch of the text search indexed (the search query writes the same expression).
            migrationBuilder.Sql("CREATE INDEX ix_customers_phone_digits_eq ON crm.customers (phone_digits)");
            migrationBuilder.Sql("CREATE INDEX ix_customers_place_trgm ON crm.customers USING gin ((coalesce(city, '') || ' ' || coalesce(lower(email), '')) gin_trgm_ops)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activities",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "contacts",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "customers",
                schema: "crm");
        }
    }
}
