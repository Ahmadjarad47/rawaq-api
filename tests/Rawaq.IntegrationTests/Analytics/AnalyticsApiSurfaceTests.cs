using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Analytics;

/// <summary>The route table of part 10 against its spec section 5, and the OpenAPI groups.</summary>
[Collection(ApiCollection.Name)]
public sealed class AnalyticsApiSurfaceTests(ApiFactory factory)
{
    private RouteEndpoint Find(string method, string route) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

    [Theory]
    [InlineData("GET", "/api/v1/analytics/daily")]
    [InlineData("GET", "/api/v1/analytics/hits")]
    public void The_stored_reads_need_dashboard_view(string method, string route)
    {
        var endpoint = Find(method, route);

        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal(["dashboard.view"], endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null));
    }

    [Fact]
    public void The_beacon_is_anonymous_with_the_analytics_ingest_limit_and_the_stream_is_anonymous_by_ticket()
    {
        var beacon = Find("POST", "/api/v1/public/analytics/hits");
        var stream = Find("GET", "/api/v1/analytics/stream");

        Assert.NotNull(beacon.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal("analytics-ingest", beacon.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName);
        Assert.NotNull(stream.Metadata.GetMetadata<IAllowAnonymous>());
    }

    [Fact]
    public async Task The_openapi_document_groups_the_analytics_routes_in_arabic()
    {
        using var client = factory.CreateBareClient();

        var paths = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json")).RootElement.GetProperty("paths");

        Assert.Equal("التحليلات: استقبال الزيارات", paths.GetProperty("/api/v1/public/analytics/hits").GetProperty("post").GetProperty("tags")[0].GetString());
        Assert.Equal("التحليلات: البث الحيّ", paths.GetProperty("/api/v1/analytics/stream").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("التحليلات: التقارير", paths.GetProperty("/api/v1/analytics/daily").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("التحليلات: التقارير", paths.GetProperty("/api/v1/analytics/hits").GetProperty("get").GetProperty("tags")[0].GetString());
    }
}
