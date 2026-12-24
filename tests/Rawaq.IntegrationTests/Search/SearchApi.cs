using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Aftersales;
using Rawaq.IntegrationTests.Catalog;
using Rawaq.IntegrationTests.Crm;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Inventory;
using Rawaq.IntegrationTests.Projects;
using Rawaq.IntegrationTests.Sales;
using Rawaq.IntegrationTests.Surveys;

namespace Rawaq.IntegrationTests.Search;

/// <summary>HTTP helpers so the part 14 scenarios read like the spec, and one data set that every group of the search can find by the word «الزعابي».</summary>
public static class SearchApi
{
    public const string Search = "/api/v1/search";

    /// <summary>The word every record of <see cref="SeedAsync"/> carries (no development record has it).</summary>
    public const string Word = "الزعابي";

    public const string CustomerName = "أحمد الزعابي";

    public const string CustomerPhone = "+965 6612 3478";

    public const string ProductNameEn = "Zaabi Pivot Door";

    /// <summary>Starts from the development CRM and sales data (which also empties the orders, door units, tickets, projects and surveys through the foreign keys) and drops the test product.</summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await factory.ExecuteAsync($"DELETE FROM catalog.products WHERE name_en = '{ProductNameEn}';");
        await factory.ResetCrmAsync();
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["products", "public-catalog", "projects", "surveys"]);
    }

    public static Task<HttpResponseMessage> GetAsync(HttpClient client, string q, string extra = "") =>
        client.GetAsync($"{Search}?q={Uri.EscapeDataString(q)}{extra}");

    public static async Task<JsonElement> OkAsync(HttpClient client, string q, string extra = "")
    {
        var response = await GetAsync(client, q, extra);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static IReadOnlyList<string> Types(JsonElement result) =>
        [.. result.GetProperty("groups").EnumerateArray().Select(g => g.GetProperty("type").GetString()!)];

    public static JsonElement? Group(JsonElement result, string type) =>
        result.GetProperty("groups").EnumerateArray().Where(g => g.GetProperty("type").GetString() == type).Select(g => (JsonElement?)g).FirstOrDefault();

    public static IReadOnlyList<JsonElement> Hits(JsonElement result, string type) =>
        Group(result, type) is { } group ? [.. group.GetProperty("hits").EnumerateArray()] : [];

    public static JsonElement Hit(JsonElement result, string type, Guid id) =>
        Hits(result, type).Single(h => h.GetProperty("id").GetGuid() == id);

    public static string Text(JsonElement element, string property) => element.GetProperty(property).GetString()!;

    /// <summary>The records of every group, all found by <see cref="Word"/> (and each by its own number or code).</summary>
    public static async Task<SearchData> SeedAsync(ApiFactory factory, HttpClient owner)
    {
        var customer = await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer(CustomerName, "contractor", CustomerPhone, "zaabi@example.com", "الجهراء"));
        var customerId = CrmApi.IdOf(customer);
        var products = await OrdersApi.ProductsAsync(owner);

        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(customerId, [OrdersApi.Item(products.Plain, 2)], site: "شاليه الخيران"));
        var orderId = OrdersApi.IdOf(order);
        // A voucher needs an active order: before the order is installed.
        var stockId = await StockApi.AddItemAsync(owner, "برغي 500 فولاذ", supplier: "مؤسسة الزعابي");
        var voucher = await StockApi.CreateVoucherOkAsync(owner, StockApi.VoucherBody(StockApi.Lines((stockId, 1)), orderId));
        Assert.True((await OrdersApi.StageAsync(owner, orderId, OrdersApi.Etag(order), 4)).IsSuccessStatusCode);
        var staged = await OrdersApi.StageAsync(owner, orderId, OrdersApi.Etag(await OrdersApi.GetAsync(owner, orderId)), 5);
        Assert.True(staged.IsSuccessStatusCode, await staged.Content.ReadAsStringAsync());
        var unitId = await AftersalesApi.FirstUnitIdAsync(owner, orderId);
        var unitCode = Text(await AftersalesApi.UnitAsync(owner, unitId), "code");
        var ticket = await AftersalesApi.CreateTicketOkAsync(owner, orderId, unitId);

        var quote = new Dictionary<string, object?> { ["customerName"] = "خالد الزعابي", ["phone"] = "+965 6699 1122", ["email"] = "visitor@example.com", ["source"] = "contact", ["notes"] = "عرض للبحث" };
        var posted = await SalesApi.PostAsync(factory.CreateBareClient(), quote);
        Assert.True(posted.IsSuccessStatusCode, await posted.Content.ReadAsStringAsync());
        var quoteRow = (await SalesApi.QuotesAsync(owner, "q=66991122")).GetProperty("items")[0];

        var contact = await owner.PostAsJsonAsync("/api/v1/contacts", CrmApi.NewContact("سلمى", "+965 9111 7788", "مندوبة", "شركة الزعابي"));
        Assert.Equal(HttpStatusCode.Created, contact.StatusCode);

        var product = await owner.PostAsJsonAsync("/api/v1/products", CatalogApi.NewProduct(ProductNameEn));
        Assert.True(product.IsSuccessStatusCode, await product.Content.ReadAsStringAsync());

        var po = await StockApi.CreatePoOkAsync(owner, StockApi.PoBody(StockApi.PoLines((stockId, 5, 1.2m)), supplier: "مؤسسة الزعابي"));

        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(name: "ناصر الزعابي", phone: "+965 6677 8899", address: "صباح الأحمد، قطعة 2"));
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(customerId, "برج الزعابي", site: "الجهراء، قطعة 9"));

        return new SearchData(
            customerId,
            orderId,
            Text(order, "no"),
            SalesApi.IdOf(quoteRow),
            Text(quoteRow, "no"),
            (await product.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid(),
            (await contact.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid(),
            stockId,
            po.GetProperty("id").GetGuid(),
            voucher.GetProperty("id").GetGuid(),
            SurveysApi.IdOf(survey),
            Text(survey, "no"),
            ProjectsApi.IdOf(project),
            AftersalesApi.IdOf(ticket),
            Text(ticket, "no"),
            unitId,
            unitCode);
    }
}
