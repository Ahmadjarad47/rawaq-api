using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;

namespace Rawaq.IntegrationTests.TeamPerformance;

/// <summary>HTTP and database helpers so the part 24 scenarios read like the spec. A test starts with no jobs and zero commission rates, and fills the jobs with SQL (a past period) or through the API.</summary>
internal static class TeamPerformanceApi
{
    public const string Report = "/api/v1/insights/teams";

    private static readonly string[] CacheTags = ["jobs", "teams", "settings", "service-tickets", "door-units", "reviews", "orders", "reports"];

    public static async Task ResetAsync(ApiFactory factory)
    {
        await factory.ResetOrdersAsync();
        await factory.ReseedOperationsAsync();
        await factory.ExecuteAsync("DELETE FROM operations.jobs; UPDATE operations.teams SET active = true; UPDATE masterdata.settings SET commission_delivery_per_job = 0, commission_installation_per_job = 0;");
        await EvictAsync(factory);
    }

    /// <summary>After a change made with SQL: the cached report and what it reads are dropped, as the ChangeMap does for a change made through the API.</summary>
    public static Task EvictAsync(ApiFactory factory) => factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(CacheTags);

    public static async Task<Guid> NewTeamAsync(HttpClient owner, string kind, string name, bool active = true)
    {
        var response = await owner.PostAsJsonAsync(OperationsApi.Teams, OperationsApi.TeamBody(name, kind, active: active));
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return OperationsApi.IdOf(await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    /// <summary>One job straight into the table (the n-th seed order; one live job per order and kind, so give each its own index).</summary>
    public static Task InsertJobAsync(ApiFactory factory, Guid teamId, string kind, int orderIndex, string firstDate, string status, string? completedAt = null, string? jobDate = null, int rescheduled = 0, int failed = 0) =>
        factory.ExecuteAsync(
            $"""
            INSERT INTO operations.jobs (id, order_id, kind, team_id, job_date, first_job_date, time_window, status, address, completed_at, reschedule_count, fail_count, created_at)
            VALUES ('{Guid.CreateVersion7()}', (SELECT id FROM sales.orders ORDER BY order_no OFFSET {orderIndex} LIMIT 1), '{kind}', '{teamId}', '{jobDate ?? firstDate}', '{firstDate}', 'am', '{status}', 'موقع', {(completedAt is null ? "NULL" : $"'{completedAt}'")}, {rescheduled}, {failed}, now())
            """);

    public static async Task<JsonElement> ReportAsync(HttpClient client, string from, string to, string? kind = null)
    {
        var url = $"{Report}?from={from}&to={to}" + (kind is null ? string.Empty : $"&kind={kind}");
        return await OperationsApi.GetAsync(client, url);
    }

    public static JsonElement RowOf(JsonElement report, Guid teamId) => report.GetProperty("teams").EnumerateArray().Single(t => t.GetProperty("teamId").GetGuid() == teamId);

}
