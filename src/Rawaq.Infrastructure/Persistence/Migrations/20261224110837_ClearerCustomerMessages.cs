using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations;

/// <summary>
/// The message texts live in the database after the first start, so a better default needs this: "your order is confirmed" for the order link (the customer already got "we received it" for the request), and a
/// quote reminder that reads right for one door. Each text changes only where it still holds the old default words: a text the office rewrote stays.
/// </summary>
public partial class _20261224110837_ClearerCustomerMessages : Migration
{
    private static readonly (string Code, string Column, string Old, string New)[] Texts =
    [
        ("tracking-link", "body_ar", "استلمنا طلبك {orderNo} من {companyName}. تابع مراحل طلبك", "تمّ تأكيد طلبك {orderNo} لدى {companyName}. تابع مراحل طلبك"),
        ("tracking-link", "body_en", "we received your order {orderNo} at {companyName}. Follow its progress", "your order {orderNo} at {companyName} is confirmed. Follow its progress"),
        ("tracking-link", "email_subject_ar", "استلمنا طلبك {orderNo} — {companyName}", "تمّ تأكيد طلبك {orderNo} — {companyName}"),
        ("tracking-link", "email_subject_en", "We received your order {orderNo} — {companyName}", "Your order {orderNo} is confirmed — {companyName}"),
        ("quote-reminder", "body_ar", "لـ {doorCount} أبواب بقيمة {total} د.ك", "(عدد الأبواب: {doorCount}) بقيمة {total} د.ك"),
        ("quote-reminder", "body_en", "for {doorCount} doors worth KWD {total}", "(doors: {doorCount}) worth KWD {total}"),
    ];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (code, column, old, @new) in Texts)
        {
            Replace(migrationBuilder, code, column, old, @new);
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (code, column, old, @new) in Texts)
        {
            Replace(migrationBuilder, code, column, @new, old);
        }
    }

    private static void Replace(MigrationBuilder migrationBuilder, string code, string column, string from, string to) =>
        migrationBuilder.Sql($"UPDATE messaging.message_templates SET {column} = replace({column}, '{from}', '{to}') WHERE code = '{code}' AND {column} LIKE '%{from}%';");
}
