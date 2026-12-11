using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Documents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "company_address_ar",
                schema: "masterdata",
                table: "settings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "الكويت");

            migrationBuilder.AddColumn<string>(
                name: "company_address_en",
                schema: "masterdata",
                table: "settings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "Kuwait");

            migrationBuilder.AddColumn<string>(
                name: "company_cr_no",
                schema: "masterdata",
                table: "settings",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "company_name_ar",
                schema: "masterdata",
                table: "settings",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "رواق");

            migrationBuilder.AddColumn<string>(
                name: "company_name_en",
                schema: "masterdata",
                table: "settings",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "Rawaq");

            migrationBuilder.AddColumn<string>(
                name: "document_note_ar",
                schema: "masterdata",
                table: "settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "document_note_en",
                schema: "masterdata",
                table: "settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "invoice_no",
                schema: "sales",
                table: "orders",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "invoiced_at",
                schema: "sales",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            // Part 13 R6: the receipt number is added empty, given to every existing payment (oldest first per Kuwait year of its creation), the yearly counter
            // is set on the last number used, and only then is the column made NOT NULL and unique.
            migrationBuilder.AddColumn<string>(
                name: "receipt_no",
                schema: "sales",
                table: "order_payments",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.Sql(
                """
                WITH ranked AS (
                    SELECT id,
                           EXTRACT(YEAR FROM created_at AT TIME ZONE 'Asia/Kuwait')::int AS yr,
                           row_number() OVER (PARTITION BY EXTRACT(YEAR FROM created_at AT TIME ZONE 'Asia/Kuwait') ORDER BY created_at, id) AS n
                    FROM sales.order_payments)
                UPDATE sales.order_payments p
                SET receipt_no = 'RCT-' || lpad(r.yr::text, 4, '0') || '-' || lpad(r.n::text, 5, '0')
                FROM ranked r
                WHERE r.id = p.id;
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO numbering.counters (scope, year, value)
                SELECT 'receipt', substring(receipt_no from 5 for 4)::smallint, max(substring(receipt_no from 10)::bigint)
                FROM sales.order_payments
                GROUP BY substring(receipt_no from 5 for 4)
                ON CONFLICT (scope, year) DO UPDATE SET value = GREATEST(numbering.counters.value, EXCLUDED.value);
                """);

            migrationBuilder.AlterColumn<string>(
                name: "receipt_no",
                schema: "sales",
                table: "order_payments",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(24)",
                oldMaxLength: 24,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_company",
                schema: "masterdata",
                table: "settings",
                sql: "char_length(company_name_ar) BETWEEN 2 AND 120 AND char_length(company_name_en) BETWEEN 2 AND 120 AND char_length(company_address_ar) <= 300 AND char_length(company_address_en) <= 300");

            migrationBuilder.AddCheckConstraint(
                name: "ck_settings_company_texts",
                schema: "masterdata",
                table: "settings",
                sql: "char_length(company_cr_no) <= 40 AND char_length(document_note_ar) <= 500 AND char_length(document_note_en) <= 500");

            migrationBuilder.CreateIndex(
                name: "ix_orders_invoice_no",
                schema: "sales",
                table: "orders",
                column: "invoice_no",
                unique: true,
                filter: "invoice_no IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_invoice",
                schema: "sales",
                table: "orders",
                sql: "(invoice_no IS NULL) = (invoiced_at IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_order_payments_receipt_no",
                schema: "sales",
                table: "order_payments",
                column: "receipt_no",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_company",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_settings_company_texts",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropIndex(
                name: "ix_orders_invoice_no",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_invoice",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_order_payments_receipt_no",
                schema: "sales",
                table: "order_payments");

            migrationBuilder.DropColumn(
                name: "company_address_ar",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "company_address_en",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "company_cr_no",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "company_name_ar",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "company_name_en",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "document_note_ar",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "document_note_en",
                schema: "masterdata",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "invoice_no",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "invoiced_at",
                schema: "sales",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "receipt_no",
                schema: "sales",
                table: "order_payments");
        }
    }
}
