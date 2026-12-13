using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.TeamsCalendar;

/// <summary>HTTP and database helpers so the part 16 scenarios read like the spec.</summary>
public static class TeamsCalendarApi
{
    public const string Calendar = "/api/v1/calendar";
    public const string Holidays = "/api/v1/holidays";

    /// <summary>The Sunday <paramref name="weeks"/> weeks after the current one, far from the seed jobs.</summary>
    public static DateOnly Sunday(int weeks = 10)
    {
        var today = DateOnly.ParseExact(OrdersApi.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return today.AddDays(-(int)today.DayOfWeek + (7 * weeks));
    }

    public static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static async Task<JsonElement> CalendarAsync(HttpClient client, DateOnly from, DateOnly to, string extra = "") =>
        await OperationsApi.GetAsync(client, $"{Calendar}?from={Iso(from)}&to={Iso(to)}{extra}");

    public static IEnumerable<JsonElement> Entries(JsonElement calendar) => calendar.GetProperty("entries").EnumerateArray();

    /// <summary>Starts from the seed: orders, the operations seed, no holidays, no after-sales rows, every team active.</summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await Aftersales.AftersalesApi.ResetAsync(factory);
        await factory.ReseedOperationsAsync();
        await factory.ExecuteAsync("DELETE FROM operations.holidays;");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["holidays", "teams", "jobs"]);
    }

    public static object TeamBody(string name, string kind, object[] members, int? capacity = null, bool active = true) =>
        new { name, nameEn = "Team " + name, kind, capacity, members, active };

    public static async Task<JsonElement> CreateTeamOkAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync(OperationsApi.Teams, body);
        Assert.True(response.StatusCode == System.Net.HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>A delivery job of a new order (stage 3) on <paramref name="day"/> for <paramref name="teamId"/>.</summary>
    public static async Task<JsonElement> DeliveryJobAsync(HttpClient owner, ProductRefs products, Guid teamId, DateOnly day, string window = "am")
    {
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        return await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, teamId, Iso(day), window));
    }
}
