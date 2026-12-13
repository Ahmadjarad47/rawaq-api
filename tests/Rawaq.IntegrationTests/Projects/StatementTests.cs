using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ClosedXML.Excel;
using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Projects;

/// <summary>S20.15 to S20.19: the account statement, its PDF and its Excel.</summary>
[Collection(ApiCollection.Name)]
public sealed class StatementTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ProjectsApi.ResetAsync(factory);

    public Task DisposeAsync() => ProjectsApi.ResetAsync(factory);

    private Guid _customer;

    private string Url(string suffix = "", string query = "") => $"/api/v1/customers/{_customer}/statement{suffix}{query}";

    /// <summary>
    /// A 100 order invoiced 40 days ago and paid 30 on day -35 (before the period); in the period (from day -30): a payment of 50 on it (day -10) is not possible
    /// (it only has 70 due) so 20 on day -5, an order of 200 and one of 300 invoiced today, and 50 paid on the 200 order on day -10.
    /// </summary>
    private async Task<(HttpClient Owner, JsonElement Statement)> StoryAsync()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        _customer = await ProjectsApi.NewCustomerAsync(owner);
        var products = await OrdersApi.ProductsAsync(owner);
        var a = await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, _customer, null, 100m));
        await factory.ExecuteAsync($"UPDATE sales.orders SET invoiced_at = now() - interval '40 days' WHERE id = '{OrdersApi.IdOf(a)}'");
        await factory.Services.GetRequiredService<Rawaq.Application.Abstractions.Caching.ICacheService>().RemoveByTagAsync(["orders", "orders:" + OrdersApi.IdOf(a)]);
        a = await OrdersApi.GetAsync(owner, OrdersApi.IdOf(a));
        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(a), OrdersApi.Etag(a), 30m, ProjectsApi.Ago(35));
        paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(a), OrdersApi.EtagOf(paid), 20m, ProjectsApi.Ago(5));
        var b = await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, _customer, null, 200m));
        await OrdersApi.PayAsync(owner, OrdersApi.IdOf(b), OrdersApi.Etag(b), 50m, ProjectsApi.Ago(10));
        await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, _customer, null, 300m));
        var response = await owner.GetAsync(Url(query: $"?from={ProjectsApi.Ago(30)}"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (owner, await IdentityApi.JsonAsync(response));
    }

    [Fact]
    public async Task S20_15_the_opening_the_running_balance_and_the_due_now_are_right()
    {
        var (owner, s) = await StoryAsync();
        using var _ = owner;

        Assert.Equal(70m, s.GetProperty("opening").GetDecimal());
        var rows = s.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(["payment", "payment", "invoice", "invoice"], rows.Select(r => r.GetProperty("kind").GetString()));
        Assert.Equal([20m, 0m, 200m, 500m], rows.Select(r => r.GetProperty("balance").GetDecimal()));
        var summary = s.GetProperty("summary");
        Assert.Equal(500m, summary.GetProperty("invoiced").GetDecimal());
        Assert.Equal(70m, summary.GetProperty("paid").GetDecimal());
        Assert.Equal(500m, summary.GetProperty("closing").GetDecimal());
        Assert.Equal(0m, summary.GetProperty("retentionHeld").GetDecimal());
        Assert.Equal(500m, summary.GetProperty("dueNow").GetDecimal());
    }

    [Fact]
    public async Task S20_16_a_payment_on_an_order_without_an_invoice_is_a_credit_and_the_order_is_listed_apart()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        _customer = await ProjectsApi.NewCustomerAsync(owner);
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await ProjectsApi.OrderAsync(owner, products, _customer, null, 400m);
        await OrdersApi.PayAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), 100m);

        var s = await IdentityApi.JsonAsync(await owner.GetAsync(Url()));

        Assert.Equal(-100m, s.GetProperty("summary").GetProperty("closing").GetDecimal());
        Assert.Equal(100m, s.GetProperty("rows")[0].GetProperty("credit").GetDecimal());
        var pending = s.GetProperty("uninvoiced")[0];
        Assert.Equal(order.GetProperty("no").GetString(), pending.GetProperty("orderNo").GetString());
        Assert.Equal(400m, pending.GetProperty("total").GetDecimal());
        Assert.Equal(100m, pending.GetProperty("paid").GetDecimal());
    }

    [Fact]
    public async Task S20_15b_with_a_project_the_retention_is_taken_off_what_is_due_now()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        _customer = await ProjectsApi.NewCustomerAsync(owner);
        var products = await OrdersApi.ProductsAsync(owner);
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(_customer, retentionPercent: 10));
        await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, _customer, ProjectsApi.IdOf(project), 1000m, "الطابق 1"));

        var s = await IdentityApi.JsonAsync(await owner.GetAsync(Url(query: $"?projectId={ProjectsApi.IdOf(project)}")));

        Assert.Equal(project.GetProperty("no").GetString(), s.GetProperty("project").GetProperty("no").GetString());
        Assert.Equal(100m, s.GetProperty("summary").GetProperty("retentionHeld").GetDecimal());
        Assert.Equal(900m, s.GetProperty("summary").GetProperty("dueNow").GetDecimal());
        var other = await owner.GetAsync(Url(query: $"?projectId={Guid.NewGuid()}"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, other.StatusCode);
    }

    [Fact]
    public async Task S20_17_the_pdf_says_statement_the_customer_and_the_closing_balance_and_english_is_left_to_right()
    {
        var (owner, _) = await StoryAsync();
        using var o = owner;

        var arabic = await owner.GetAsync(Url(".pdf", $"?from={ProjectsApi.Ago(30)}"));
        var bytes = await arabic.Content.ReadAsByteArrayAsync();
        var text = DocumentsApi.PdfText(bytes);
        var english = await owner.GetAsync(Url(".pdf", $"?from={ProjectsApi.Ago(30)}&lang=en"));
        var englishText = DocumentsApi.PdfText(await english.Content.ReadAsByteArrayAsync());
        var bad = await owner.GetAsync(Url(".pdf", "?lang=fr"));

        Assert.Equal(HttpStatusCode.OK, arabic.StatusCode);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes[..4]));
        Assert.StartsWith("inline", arabic.Content.Headers.ContentDisposition!.DispositionType, StringComparison.Ordinal);
        Assert.StartsWith("statement-", arabic.Content.Headers.ContentDisposition.FileName!.Trim('"'), StringComparison.Ordinal);
        Assert.True(DocumentsApi.Has(text, "كشف حساب"), text);
        Assert.True(DocumentsApi.Has(text, "مقاول الكشف"), text);
        Assert.Contains("500.000", text, StringComparison.Ordinal);
        Assert.Contains("Account statement", englishText, StringComparison.Ordinal);
        Assert.Contains("500.000", englishText, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Document.InvalidLang", await IdentityApi.CodeAsync(bad));
    }

    [Fact]
    public async Task S20_17b_forty_movements_run_over_pages_and_every_later_page_carries_the_balance()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        _customer = await ProjectsApi.NewCustomerAsync(owner);
        var products = await OrdersApi.ProductsAsync(owner);
        for (var i = 0; i < 20; i++)
        {
            var order = await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, _customer, null, 10m));
            await OrdersApi.PayAsync(owner, OrdersApi.IdOf(order), OrdersApi.Etag(order), 4m);
        }

        var pdf = await owner.GetAsync(Url(".pdf"));
        var pages = DocumentsApi.PdfPages(await pdf.Content.ReadAsByteArrayAsync());

        Assert.True(pages.Count >= 2, $"pages: {pages.Count}");
        Assert.True(DocumentsApi.Has(pages[1], "الرصيد المنقول"), pages[1]);
        Assert.True(DocumentsApi.Has(pages[1], "الرصيد"), pages[1]);
    }

    [Fact]
    public async Task S20_18_the_workbook_has_two_sheets_right_to_left_a_merged_title_a_frozen_header_numbers_and_a_subtotal()
    {
        var (owner, _) = await StoryAsync();
        using var o = owner;
        var response = await owner.GetAsync(Url(".xlsx", $"?from={ProjectsApi.Ago(30)}"));
        using var book = DocumentsApi.OpenWorkbook(await response.Content.ReadAsByteArrayAsync());
        var movements = book.Worksheet(1);
        var summary = book.Worksheet(2);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, book.Worksheets.Count);
        Assert.True(movements.RightToLeft);
        Assert.True(movements.Cell(1, 1).IsMerged());
        Assert.Equal(3, movements.SheetView.SplitRow);
        Assert.NotNull(movements.AutoFilter);
        Assert.Equal(70d, movements.Cell(4, 9).GetDouble());
        Assert.Equal(50d, movements.Cell(5, 8).GetDouble());
        
        Assert.Contains("I4+G5-H5", movements.Cell(5, 9).FormulaA1, StringComparison.Ordinal);
        Assert.Contains(summary.CellsUsed(), c => c.HasFormula && c.FormulaA1.Contains("SUBTOTAL", StringComparison.Ordinal));
        var denied = Guid.CreateVersion7();
        factory.Permissions.Grant(denied, "orders.view");
        using var viewer = factory.ClientFor(denied);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(Url(".xlsx"))).StatusCode);
    }

    [Fact]
    public async Task S20_19_a_period_over_five_years_or_backwards_is_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        _customer = await ProjectsApi.NewCustomerAsync(owner);

        var long5 = await owner.GetAsync(Url(query: $"?from={OrdersApi.DaysFromToday(-2000)}"));
        var backwards = await owner.GetAsync(Url(query: $"?from={OrdersApi.DaysFromToday(5)}&to={OrdersApi.Today()}"));

        Assert.Equal(HttpStatusCode.BadRequest, long5.StatusCode);
        Assert.Equal("Statement.RangeInvalid", await IdentityApi.CodeAsync(long5));
        Assert.Equal("Statement.RangeInvalid", await IdentityApi.CodeAsync(backwards));
    }
}
