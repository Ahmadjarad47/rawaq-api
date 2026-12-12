using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Operations;

namespace Rawaq.IntegrationTests.TeamPerformance;

/// <summary>The route table of part 24 against its spec section 5, the development seed of its section 6 and the new job fields of section 5.</summary>
[Collection(ApiCollection.Name)]
public sealed class TeamPerformanceSurfaceTests(ApiFactory factory) : IAsyncLifetime
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/insights/teams", "delivery.view" },
        { "GET", "/api/v1/insights/teams/{teamId:guid}/jobs", "delivery.view" },
        { "GET", "/api/v1/insights/teams/export", "delivery.view" },
        { "PUT", "/api/v1/settings/commission", "accounting.edit" },
    };

    public Task InitializeAsync() => factory.ReseedOperationsAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_24_exists_with_the_documented_permission_and_no_new_permission_key_is_needed(string method, string route, string permission)
    {
        var endpoint = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();

        Assert.Equal([permission], policies);
    }

    [Fact]
    public async Task Section_6_the_development_seed_has_commission_rates_a_late_rescheduled_done_job_and_a_failed_one()
    {
        Assert.Equal("2.000,5.000", await factory.ScalarAsync("SELECT commission_delivery_per_job::text || ',' || commission_installation_per_job::text FROM masterdata.settings"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'done' AND reschedule_count = 1 AND first_job_date < job_date"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE status = 'failed' AND fail_count = 1"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.jobs WHERE first_job_date IS NULL OR reschedule_count < 0 OR fail_count < 0"));

        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var from = DateOnly.ParseExact(IdentityApi.KuwaitToday(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).AddDays(-30).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var report = await TeamPerformanceApi.ReportAsync(owner, from, IdentityApi.KuwaitToday());
        var totals = report.GetProperty("totals").GetProperty("all");
        Assert.True(totals.GetProperty("jobsDone").GetInt32() >= 2);
        Assert.True(totals.GetProperty("onTime").GetInt32() < totals.GetProperty("jobsDone").GetInt32());
    }

    [Fact]
    public async Task The_job_responses_carry_the_first_day_and_the_two_counters()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var week = await OperationsApi.GetAsync(owner, $"{OperationsApi.Jobs}?from={IdentityApi.KuwaitToday()}&to={IdentityApi.KuwaitToday()}");
        var any = week.EnumerateArray().FirstOrDefault();
        var id = Guid.Parse(await factory.ScalarAsync("SELECT id FROM operations.jobs WHERE reschedule_count = 1 LIMIT 1"));

        var job = await OperationsApi.JobAsync(owner, id);

        Assert.True(job.TryGetProperty("firstJobDate", out var first) && first.ValueKind == JsonValueKind.String);
        Assert.Equal(1, job.GetProperty("rescheduleCount").GetInt32());
        Assert.Equal(0, job.GetProperty("failCount").GetInt32());
        Assert.NotEqual(first.GetString(), job.GetProperty("date").GetString());
        Assert.True(any.ValueKind is JsonValueKind.Undefined || any.TryGetProperty("failCount", out _));
    }
}
