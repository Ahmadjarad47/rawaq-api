using System.Text.Json;
using QuestPDF.Fluent;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Documents;
using Rawaq.IntegrationTests.Identity;



namespace Rawaq.IntegrationTests.Projects;

/// <summary>Developer aid: with <c>RAWAQ_PREVIEW_DIR</c> set, draws the statement PDF pages as PNG files so the layout can be looked at without a PDF viewer.</summary>

public static class PreviewStatement
{

    public static async Task DrawAsync(HttpClient owner, Guid customer)
    {
        if (Environment.GetEnvironmentVariable("RAWAQ_PREVIEW_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var s = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/customers/{customer}/statement?from={ProjectsApi.Ago(60)}"));
        var rows = s.GetProperty("rows").EnumerateArray().Select(r => new StatementLine(
            DateOnly.Parse(r.GetProperty("date").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
            r.GetProperty("kind").GetString() switch { "invoice" => StatementLineKind.Invoice, "payment" => StatementLineKind.Payment, _ => StatementLineKind.RetentionRelease },
            r.GetProperty("ref").GetString()!, r.GetProperty("orderNo").GetString(), r.GetProperty("projectNo").GetString(), r.GetProperty("phase").GetString(),
            r.GetProperty("debit").GetDecimal(), r.GetProperty("credit").GetDecimal(), r.GetProperty("balance").GetDecimal())).ToList();
        var pending = s.GetProperty("uninvoiced").EnumerateArray().Select(o => new StatementPendingOrder(
            o.GetProperty("orderNo").GetString()!, DateOnly.Parse(o.GetProperty("orderDate").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
            o.GetProperty("projectNo").GetString(), o.GetProperty("phase").GetString(), o.GetProperty("total").GetDecimal(), o.GetProperty("paid").GetDecimal())).ToList();
        var sum = s.GetProperty("summary");
        var project = new StatementProject(Guid.NewGuid(), "PRJ-2026-001", "برج السالمية", "السالمية، قطعة 4", ProjectStatus.HandedOver, 10m);
        foreach (var language in new[] { DocumentLanguage.Ar, DocumentLanguage.En })
        {
            var document = new StatementDocument(
                language, DateOnly.FromDateTime(DateTime.UtcNow), new StatementCustomer(Guid.NewGuid(), "شركة الخليج للمقاولات", "contractor", "+965 2245 1100", 30),
                language == DocumentLanguage.Ar ? "مقاول" : "Contractor", project, DateOnly.Parse(s.GetProperty("from").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
                DateOnly.Parse(s.GetProperty("to").GetString()!, System.Globalization.CultureInfo.InvariantCulture), s.GetProperty("opening").GetDecimal(), rows, pending,
                new StatementSummary(sum.GetProperty("invoiced").GetDecimal(), sum.GetProperty("paid").GetDecimal(), sum.GetProperty("retentionHeld").GetDecimal(), sum.GetProperty("dueNow").GetDecimal(), sum.GetProperty("closing").GetDecimal()),
                new CompanyInfo("رواق", "Rawaq", "الكويت، حولي، شارع تونس", "Kuwait, Hawalli, Tunis Street", "123456", "الأسعار بالدينار الكويتي.", "Prices in Kuwaiti dinar."),
                new ContactInfo("+965 2222 0000", "96550000000", "info@rawaq.example"));
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            var pages = new StatementPdfDocument(document).GenerateImages().ToList();
            for (var i = 0; i < pages.Count; i++)
            {
                await File.WriteAllBytesAsync(Path.Combine(folder, $"statement-{language}-{i + 1}.png"), pages[i]);
            }
        }
    }
}
