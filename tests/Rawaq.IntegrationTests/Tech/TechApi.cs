using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Files;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;
using Rawaq.IntegrationTests.Sales;
using Rawaq.IntegrationTests.Surveys;
using Rawaq.IntegrationTests.TeamsCalendar;

namespace Rawaq.IntegrationTests.Tech;

/// <summary>HTTP and database helpers so the part 17 scenarios read like the spec.</summary>
public static class TechApi
{
    public const string Base = "/api/v1/tech";

    public static readonly string[] Technician = ["delivery.view", "delivery.edit", "aftersales.view", "aftersales.edit"];

    /// <summary>From the seed: orders, teams and jobs back, no attachments, default file settings, no surveys, no keys.</summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await TeamsCalendarApi.ResetAsync(factory);
        await FilesApi.ResetAsync(factory);
        await SurveysApi.ResetAsync(factory);
        await factory.ExecuteAsync("DELETE FROM operations.tech_requests; DELETE FROM operations.field_notes;");
    }

    /// <summary>A bare user with <paramref name="permissions"/>, linked to <paramref name="teams"/> as a new last member of each.</summary>
    public static async Task<(HttpClient Client, Guid UserId)> TechnicianAsync(ApiFactory factory, Guid[] teams, params string[] permissions)
    {
        var id = Guid.CreateVersion7();
        foreach (var permission in permissions.Length == 0 ? Technician : permissions)
        {
            factory.Permissions.Grant(id, permission);
        }

        var client = factory.ClientFor(id);
        foreach (var team in teams)
        {
            await factory.ExecuteAsync($"""
                INSERT INTO operations.team_members (team_id, position, name, user_id)
                VALUES ('{team}', (SELECT coalesce(max(position), 0) + 1 FROM operations.team_members WHERE team_id = '{team}'), 'فني تجريبي', '{id}');
                """);
        }

        return (client, id);
    }

    public static DateOnly Today() => DateOnly.ParseExact(OrdersApi.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A delivery job of a new order (stage 3) for <paramref name="team"/>, moved by SQL to today plus <paramref name="offset"/> days (any weekday, so the scenario does not depend on the day it runs).</summary>
    public static async Task<JsonElement> DeliveryJobAsync(ApiFactory factory, HttpClient owner, ProductRefs products, Guid team, int offset = 0)
    {
        var (orderId, _) = await OperationsApi.OrderAtStageAsync(owner, products, 3);
        var job = await OperationsApi.CreateJobOkAsync(owner, OperationsApi.JobBody(orderId, team, OperationsApi.WorkDay(1)));
        await factory.ExecuteAsync($"UPDATE operations.jobs SET job_date = '{Iso(Today().AddDays(offset))}' WHERE id = '{OperationsApi.IdOf(job)}';");
        return await OperationsApi.JobAsync(owner, OperationsApi.IdOf(job));
    }

    public static async Task<JsonElement> GetOkAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(Base + path);
        Assert.True(response.IsSuccessStatusCode, $"{path} gave {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string? etag = null, object? body = null, Guid? key = null, string? rawKey = null)
    {
        var request = new HttpRequestMessage(method, Base + path);
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }

        if ((rawKey ?? key?.ToString()) is { } k)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", k);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> StatusAsync(HttpClient client, Guid jobId, string etag, string status, Guid? key = null) =>
        SendAsync(client, HttpMethod.Post, $"/jobs/{jobId}/status", etag, new { status }, key);

    public static Task<HttpResponseMessage> NoteAsync(HttpClient client, string owner, Guid id, string? text, Guid? key = null) =>
        SendAsync(client, HttpMethod.Post, $"/{owner}/{id}/notes", null, new { text }, key);

    public static async Task<JsonElement> BodyOf(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    public static string ETagOf(HttpResponseMessage response) => response.Headers.ETag!.Tag;

    public static bool IsReplay(HttpResponseMessage response) => response.Headers.TryGetValues("Idempotent-Replay", out var values) && values.Single() == "true";

    public static async Task AssertStatus(HttpStatusCode expected, HttpResponseMessage response) =>
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

    public static IEnumerable<Guid> Ids(JsonElement list) => list.EnumerateArray().Select(i => i.GetProperty("id").GetGuid());
}
