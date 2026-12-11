using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Documents;

/// <summary>S13.1 to S13.14: the invoice and the receipt PDFs, the invoice number, the company settings and the Excel exports (S13.15 is in <see cref="DocumentsMigrationTests"/>).</summary>
[Collection(ApiCollection.Name)]
public sealed class DocumentsTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ResetAsync();

    public Task DisposeAsync() => ResetAsync();

    private async Task ResetAsync()
    {
        await factory.ResetOrdersAsync();
        await factory.ExecuteAsync(
            "UPDATE masterdata.settings SET company_name_ar = 'رواق', company_name_en = 'Rawaq', company_address_ar = 'الكويت', company_address_en = 'Kuwait', company_cr_no = NULL, document_note_ar = NULL, document_note_en = NULL;");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["settings", "master-data"]);
    }

    private static string Year() => DocumentsApi.OrdersApiYear();

    private async Task<(HttpClient Owner, JsonElement Order)> NewOrderAsync(decimal total = 100m)
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        return (owner, await OrdersApi.CreateSimpleAsync(owner, products, total));
    }

    [Fact]
    public async Task S13_1_issuing_an_invoice_gives_the_next_number_and_issuing_again_gives_the_same_one()
    {
        var (owner, order) = await NewOrderAsync();
        var before = await DocumentsApi.CounterAsync(factory, "invoice");

        var first = await DocumentsApi.IssueAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order));
        var issued = await DocumentsApi.JsonAsync(first);
        var again = await DocumentsApi.IssueAsync(owner, OrdersApi.IdOf(order), OrdersApi.EtagOf(first));
        var second = await DocumentsApi.JsonAsync(again);
        await factory.DrainOutboxAsync();

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal($"INV-{Year()}-{before + 1:D5}", issued.GetProperty("invoiceNo").GetString());
        Assert.NotEqual(JsonValueKind.Null, issued.GetProperty("invoicedAt").ValueKind);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(issued.GetProperty("invoiceNo").GetString(), second.GetProperty("invoiceNo").GetString());
        Assert.Equal(before + 1, await DocumentsApi.CounterAsync(factory, "invoice"));
        Assert.NotEqual(OrdersApi.Etag(order), OrdersApi.EtagOf(first));
        var detail = await OrdersApi.GetAsync(owner, OrdersApi.IdOf(order));
        Assert.Equal(issued.GetProperty("invoiceNo").GetString(), detail.GetProperty("invoiceNo").GetString());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'order' AND topic = 'orders' AND text LIKE '%{issued.GetProperty("invoiceNo").GetString()}%'"));
    }

    [Fact]
    public async Task S13_2_a_cancelled_order_gets_no_invoice()
    {
        var (owner, order) = await NewOrderAsync();
        var cancelled = await OrdersApi.CancelAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order));

        var response = await DocumentsApi.IssueAsync(owner, OrdersApi.IdOf(order), OrdersApi.EtagOf(cancelled));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Order.Cancelled", await IdentityApi.CodeAsync(response));
    }

    [Fact]
    public async Task S13_3_issuing_needs_the_current_etag()
    {
        var (owner, order) = await NewOrderAsync();
        var id = OrdersApi.IdOf(order);

        var missing = await DocumentsApi.IssueAsync(owner, id, null);
        var stale = await DocumentsApi.IssueAsync(owner, id, "\"1\"");

        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    [Fact]
    public async Task S13_4_the_invoice_before_issue_is_a_proforma_with_no_invoice_number()
    {
        var (owner, order) = await NewOrderAsync();

        var response = await DocumentsApi.InvoicePdfAsync(owner, OrdersApi.IdOf(order));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var text = DocumentsApi.PdfText(bytes);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("inline", response.Content.Headers.ContentDisposition!.DispositionType, StringComparison.Ordinal);
        Assert.Equal($"proforma-{order.GetProperty("no").GetString()}.pdf", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.True(DocumentsApi.Has(text, "مبدئية"), text);
        Assert.DoesNotContain("INV-", text, StringComparison.Ordinal);
        Assert.Contains(order.GetProperty("no").GetString()!, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S13_5_an_issued_invoice_is_a_pdf_with_the_invoice_number_the_order_number_and_the_total()
    {
        var (owner, order) = await NewOrderAsync(1234.5m);
        var issued = await DocumentsApi.IssueAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order));
        var number = (await DocumentsApi.JsonAsync(issued)).GetProperty("invoiceNo").GetString()!;

        var response = await DocumentsApi.InvoicePdfAsync(owner, OrdersApi.IdOf(order));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var text = DocumentsApi.PdfText(bytes);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes[..4]));
        Assert.Equal($"{number}.pdf", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.Contains(number, text, StringComparison.Ordinal);
        Assert.Contains(order.GetProperty("no").GetString()!, text, StringComparison.Ordinal);
        Assert.Contains("1,234.500", text, StringComparison.Ordinal);
        Assert.False(DocumentsApi.Has(text, "مبدئية"), text);
    }

    [Fact]
    public async Task S13_6_an_order_of_sixty_lines_runs_over_pages_and_the_table_header_repeats()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var items = Enumerable.Range(0, 60).Select(_ => (object)OrdersApi.Item(products.Plain, 1, 10m)).ToArray();
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), items));

        var response = await DocumentsApi.InvoicePdfAsync(owner, OrdersApi.IdOf(order));
        var pages = DocumentsApi.PdfPages(await response.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(pages.Count >= 2, $"pages: {pages.Count}");
        Assert.All(pages, page => Assert.True(DocumentsApi.Has(page, "المنتج"), page));
    }

    [Fact]
    public async Task S13_7_a_payment_gets_a_serial_receipt_number_and_its_receipt_has_the_amount_in_words()
    {
        var (owner, order) = await NewOrderAsync(500m);
        var id = OrdersApi.IdOf(order);
        var before = await DocumentsApi.CounterAsync(factory, "receipt");

        var first = await OrdersApi.PayAsync(owner, id, OrdersApi.Etag(order), 120);
        var second = await OrdersApi.PayAsync(owner, id, OrdersApi.EtagOf(first), 40);
        var payments = (await DocumentsApi.JsonAsync(second)).GetProperty("payments").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal($"RCT-{Year()}-{before + 1:D5}", payments[0].GetProperty("receiptNo").GetString());
        Assert.Equal($"RCT-{Year()}-{before + 2:D5}", payments[1].GetProperty("receiptNo").GetString());
        var receipt = await DocumentsApi.ReceiptPdfAsync(owner, id, payments[0].GetProperty("id").GetGuid());
        var bytes = await receipt.Content.ReadAsByteArrayAsync();
        var text = DocumentsApi.PdfText(bytes);
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        Assert.Equal("application/pdf", receipt.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"RCT-{Year()}-{before + 1:D5}.pdf", receipt.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        Assert.Contains($"RCT-{Year()}-{before + 1:D5}", text, StringComparison.Ordinal);
        Assert.Contains("120.000", text, StringComparison.Ordinal);
        Assert.True(DocumentsApi.Has(text, "مئة وعشرون ديناراً كويتياً فقط لا غير"), text);

        // Deleting a payment leaves a gap: the next receipt is not the one that was taken away.
        var removed = await OrdersApi.DeletePaymentAsync(owner, id, payments[1].GetProperty("id").GetGuid(), OrdersApi.EtagOf(second));
        var third = await OrdersApi.PayAsync(owner, id, OrdersApi.EtagOf(removed), 10);
        var last = (await DocumentsApi.JsonAsync(third)).GetProperty("payments").EnumerateArray().Last();
        Assert.Equal($"RCT-{Year()}-{before + 3:D5}", last.GetProperty("receiptNo").GetString());
    }

    [Fact]
    public async Task S13_8_a_receipt_for_a_payment_of_another_order_is_404()
    {
        var (owner, order) = await NewOrderAsync(200m);
        var products = await OrdersApi.ProductsAsync(owner);
        var other = await OrdersApi.CreateSimpleAsync(owner, products, 300m, customer: 2);
        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(other), OrdersApi.Etag(other), 50);
        var paymentId = (await DocumentsApi.JsonAsync(paid)).GetProperty("payments")[0].GetProperty("id").GetGuid();

        var response = await DocumentsApi.ReceiptPdfAsync(owner, OrdersApi.IdOf(order), paymentId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task S13_9_an_unknown_language_is_400_and_english_gives_an_english_pdf()
    {
        var (owner, order) = await NewOrderAsync();
        var id = OrdersApi.IdOf(order);

        var bad = await DocumentsApi.InvoicePdfAsync(owner, id, "fr");
        var badReceipt = await DocumentsApi.ReceiptPdfAsync(owner, id, Guid.NewGuid(), "fr");
        var english = await DocumentsApi.InvoicePdfAsync(owner, id, "en");
        var text = DocumentsApi.PdfText(await english.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Document.InvalidLang", await IdentityApi.CodeAsync(bad));
        Assert.Equal(HttpStatusCode.BadRequest, badReceipt.StatusCode);
        Assert.Equal(HttpStatusCode.OK, english.StatusCode);
        Assert.Contains("Proforma invoice", text, StringComparison.Ordinal);
        Assert.Contains("Unit price", text, StringComparison.Ordinal);
        Assert.Contains("KWD", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S13_10_the_documents_need_orders_view_and_the_invoice_issue_needs_accounting_create()
    {
        var (owner, order) = await NewOrderAsync();
        var id = OrdersApi.IdOf(order);
        var nobody = factory.ClientFor(Guid.CreateVersion7());
        var viewerId = Guid.CreateVersion7();
        factory.Permissions.Grant(viewerId, "orders.view");
        using var viewer = factory.ClientFor(viewerId);
        using var anonymous = factory.CreateBareClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await DocumentsApi.InvoicePdfAsync(nobody, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DocumentsApi.ReceiptPdfAsync(nobody, id, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await DocumentsApi.InvoicePdfAsync(anonymous, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await DocumentsApi.IssueAsync(anonymous, id, OrdersApi.Etag(order))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DocumentsApi.InvoicePdfAsync(viewer, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DocumentsApi.IssueAsync(viewer, id, OrdersApi.Etag(order))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DocumentsApi.IssueAsync(owner, id, OrdersApi.Etag(order))).StatusCode);
    }

    [Fact]
    public async Task S13_11_the_orders_export_as_xlsx_is_a_designed_right_to_left_sheet_with_real_numbers_and_subtotals()
    {
        var (owner, order) = await NewOrderAsync(250m);
        await OrdersApi.PayAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), 100);

        var response = await owner.GetAsync("/api/v1/orders/export?format=xlsx&sort=newest");
        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'), StringComparison.Ordinal);
        using var workbook = DocumentsApi.OpenWorkbook(bytes);
        var sheet = workbook.Worksheet(1);
        AssertDesignedSheet(sheet);
        var headers = sheet.Row(3).CellsUsed().Select(c => c.GetString()).ToList();
        var totalColumn = headers.IndexOf("المجموع") + 1;
        var dueColumn = headers.IndexOf("الاستحقاق") + 1;
        var lastData = sheet.LastRowUsed()!.RowNumber() - 1;
        Assert.True(totalColumn > 0 && dueColumn > 0);
        Assert.Equal(XLDataType.Number, sheet.Cell(4, totalColumn).DataType);
        Assert.Equal(XLDataType.DateTime, sheet.Cell(4, dueColumn).DataType);
        Assert.Equal("#,##0.000", sheet.Cell(4, totalColumn).Style.NumberFormat.Format);
        Assert.Contains("SUBTOTAL", sheet.Cell(lastData + 1, totalColumn).FormulaA1, StringComparison.Ordinal);
        Assert.Equal(29, lastData - 3);
    }

    public static TheoryData<string> OtherExports => new()
    {
        { "/api/v1/customers/export" },
        { "/api/v1/contacts/export" },
        { "/api/v1/stock/export" },
        { "/api/v1/users/export" },
        { "/api/v1/audit/export" },
    };

    [Theory]
    [MemberData(nameof(OtherExports))]
    public async Task S13_12_every_other_export_is_the_same_designed_sheet(string url)
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var today = OrdersApi.Today();
        var query = url.EndsWith("audit/export", StringComparison.Ordinal) ? $"?format=xlsx&from={today}&to={today}" : "?format=xlsx";
        await owner.GetAsync("/api/v1/customers");

        var response = await owner.GetAsync(url + query);
        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType);
        using var workbook = DocumentsApi.OpenWorkbook(bytes);
        AssertDesignedSheet(workbook.Worksheet(1));
    }

    [Fact]
    public async Task S13_13_an_unknown_export_format_is_400()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await owner.GetAsync("/api/v1/orders/export?format=pdf");
        var csv = await owner.GetAsync("/api/v1/orders/export?format=csv");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Export.InvalidFormat", await IdentityApi.CodeAsync(response));
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task S13_14_the_company_details_show_on_the_invoice_and_an_empty_name_is_400_with_the_failed_rule()
    {
        var (owner, order) = await NewOrderAsync();
        var settings = await owner.GetAsync("/api/v1/settings");
        var body = new { nameAr = "شركة الاختبار", nameEn = "Test Doors Co", addressAr = "حولي", addressEn = "Hawalli", crNo = "998877", noteAr = "شرط", noteEn = "Test terms line" };

        var updated = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/company", OrdersApi.EtagOf(settings), body);
        var json = await DocumentsApi.JsonAsync(updated);
        var pdf = await DocumentsApi.InvoicePdfAsync(owner, OrdersApi.IdOf(order), "en");
        var text = DocumentsApi.PdfText(await pdf.Content.ReadAsByteArrayAsync());
        var invalid = await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/company", OrdersApi.EtagOf(updated), body with { nameAr = "" });
        var problem = await DocumentsApi.JsonAsync(invalid);
        var current = await owner.GetAsync("/api/v1/settings");

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("Test Doors Co", json.GetProperty("company").GetProperty("nameEn").GetString());
        Assert.Equal("998877", json.GetProperty("company").GetProperty("crNo").GetString());
        Assert.Contains("Test Doors Co", text, StringComparison.Ordinal);
        Assert.Contains("998877", text, StringComparison.Ordinal);
        Assert.Contains("Test terms line", text, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("Settings.CompanyInvalid", problem.GetProperty("code").GetString());
        Assert.Equal(["name"], problem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!).ToArray());
        Assert.Equal("Test Doors Co", (await DocumentsApi.JsonAsync(current)).GetProperty("company").GetProperty("nameEn").GetString());
        Assert.Equal(HttpStatusCode.PreconditionRequired, (await IdentityApi.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/company", null, body)).StatusCode);
    }

    private static void AssertDesignedSheet(IXLWorksheet sheet)
    {
        Assert.True(sheet.RightToLeft, "the sheet is right to left");
        Assert.True(sheet.Cell(1, 1).IsMerged(), "the title row is merged");
        Assert.Contains("—", sheet.Cell(1, 1).GetString(), StringComparison.Ordinal);
        Assert.Contains("صدر", sheet.Cell(2, 1).GetString(), StringComparison.Ordinal);
        Assert.Equal(3, sheet.SheetView.SplitRow);
        Assert.True(sheet.AutoFilter.IsEnabled, "the header has an auto filter");
        Assert.Equal((0x1C, 0x1C, 0x1A), (sheet.Cell(1, 1).Style.Fill.BackgroundColor.Color.R, sheet.Cell(1, 1).Style.Fill.BackgroundColor.Color.G, sheet.Cell(1, 1).Style.Fill.BackgroundColor.Color.B));
        Assert.True(sheet.Cell(3, 1).Style.Font.Bold);
        Assert.True(sheet.Cell(3, 1).GetString().Length > 0);
        Assert.Equal(XLPageOrientation.Landscape, sheet.PageSetup.PageOrientation);
        Assert.Equal(1, sheet.PageSetup.PagesWide);
    }
}
