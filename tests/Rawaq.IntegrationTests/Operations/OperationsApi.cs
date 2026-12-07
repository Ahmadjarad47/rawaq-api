using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>HTTP and database helpers so the part 08 scenarios read like the spec.</summary>
public static class OperationsApi
{
    public const string Stations = "/api/v1/stations";
    public const string Inspections = "/api/v1/inspections";
    public const string Teams = "/api/v1/teams";
    public const string Jobs = "/api/v1/jobs";

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static async Task<JsonElement> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, $"{url} gave {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<string> CodeOf(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    /// <summary>The first day on or after today plus <paramref name="offset"/> that is not a Friday or a Saturday, as <c>yyyy-MM-dd</c> (Kuwait).</summary>
    public static string WorkDay(int offset = 0)
    {
        var day = DateOnly.ParseExact(OrdersApi.DaysFromToday(offset), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        while (day.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
        {
            day = day.AddDays(1);
        }

        return day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The first Friday on or after today plus <paramref name="offset"/>, as <c>yyyy-MM-dd</c>.</summary>
    public static string Friday(int offset = 0)
    {
        var day = DateOnly.ParseExact(OrdersApi.DaysFromToday(offset), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        while (day.DayOfWeek != DayOfWeek.Friday)
        {
            day = day.AddDays(1);
        }

        return day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>A new order (one plain PVC line) moved to <paramref name="stage"/> through the API; returns its id, number and the current ETag.</summary>
    public static async Task<(Guid Id, string No)> OrderAtStageAsync(HttpClient owner, ProductRefs products, int stage, Guid? product = null, int customer = 1)
    {
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(customer), [OrdersApi.Item(product ?? products.Plain, 2, 50m, product is null || product == products.Plain ? "white" : "black")]));
        var id = OrdersApi.IdOf(order);
        if (stage > 0)
        {
            var response = await OrdersApi.StageAsync(owner, id, OrdersApi.Etag(order), stage);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }

        return (id, order.GetProperty("no").GetString()!);
    }

    public static async Task<JsonElement> OrderAsync(HttpClient client, Guid id) => await OrdersApi.GetAsync(client, id);

    /// <summary>The id of the team of a kind whose name is first (the seed has two of each).</summary>
    public static async Task<Guid> TeamAsync(ApiFactory factory, string kind, int index = 0) =>
        Guid.Parse(await factory.ScalarAsync($"SELECT id FROM operations.teams WHERE kind = '{kind}' ORDER BY name OFFSET {index} LIMIT 1"));

    public static object InspectionBody(Guid orderId, IEnumerable<(string Code, bool Pass)> results, string? outcome = null, string inspector = "أحمد الكندري", string? date = null, string? notes = null) => new Dictionary<string, object?>
    {
        ["orderId"] = orderId,
        ["date"] = date,
        ["inspector"] = inspector,
        ["outcome"] = outcome,
        ["notes"] = notes,
        ["results"] = results.Select(r => new { itemCode = r.Code, pass = r.Pass, note = r.Pass ? null : "يحتاج معالجة" }).ToArray(),
    };

    public static readonly (string Code, bool Pass)[] AllPass = [("dim-size", true), ("surf-clean", true), ("pack-wrap", true)];

    public static (string Code, bool Pass)[] Failing(int defects) =>
        [.. new[] { "dim-size", "dim-square", "surf-clean", "fin-color", "hw-hinges" }.Select((c, i) => (c, Pass: i >= defects))];

    public static Task<HttpResponseMessage> RecordAsync(HttpClient client, object body) => client.PostAsJsonAsync(Inspections, body);

    public static object JobBody(Guid orderId, Guid teamId, string date, string window = "am", string? address = null, string? notes = null, string? kind = null) => new Dictionary<string, object?>
    {
        ["orderId"] = orderId,
        ["teamId"] = teamId,
        ["kind"] = kind,
        ["date"] = date,
        ["window"] = window,
        ["address"] = address,
        ["notes"] = notes,
    };

    public static Task<HttpResponseMessage> CreateJobAsync(HttpClient client, object body) => client.PostAsJsonAsync(Jobs, body);

    public static async Task<JsonElement> CreateJobOkAsync(HttpClient client, object body)
    {
        var response = await CreateJobAsync(client, body);
        Assert.True(response.StatusCode == System.Net.HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> StatusAsync(HttpClient client, JsonElement job, string status) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Jobs}/{IdOf(job)}/status", Etag(job), new { status });

    public static Task<HttpResponseMessage> StatusAsync(HttpClient client, Guid id, string etag, string status) =>
        IdentityApi.SendAsync(client, HttpMethod.Post, $"{Jobs}/{id}/status", etag, new { status });

    public static async Task<JsonElement> JobAsync(HttpClient client, Guid id) => await GetAsync(client, $"{Jobs}/{id}");

    public static object StationBody(string name = "محطة جديدة", string kind = "cutting", int? doors = 10, bool active = true, int? sortOrder = null) =>
        new { name, nameEn = "New station", kind, doorsPerDay = doors, active, sortOrder };

    public static object TeamBody(string name = "فريق جديد", string kind = "delivery", string[]? members = null, bool active = true) =>
        new { name, nameEn = "New team", kind, members = members ?? ["خالد", "ناصر"], active };

    public static async Task<JsonElement> StationByKindAsync(HttpClient client, string kind) =>
        (await GetAsync(client, Stations)).EnumerateArray().Single(s => s.GetProperty("kind").GetString() == kind);
}
