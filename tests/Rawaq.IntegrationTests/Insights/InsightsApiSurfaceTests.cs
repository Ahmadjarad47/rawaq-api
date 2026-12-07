using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Insights;

/// <summary>The route table of part 09 against its spec section 5, and the OpenAPI groups.</summary>
[Collection(ApiCollection.Name)]
public sealed class InsightsApiSurfaceTests(ApiFactory factory)
{
    public static TheoryData<string, string> Routes => new()
    {
        { "/api/v1/insights/dashboard", "dashboard.view" },
        { "/api/v1/insights/revenue/monthly", "dashboard.view" },
        { "/api/v1/insights/profit", "accounting.view" },
        { "/api/v1/insights/receivables-aging", "accounting.view" },
        { "/api/v1/insights/quality", "quality.view" },
        { "/api/v1/insights/delivery", "delivery.view" },
    };

    private RouteEndpoint Find(string route) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Single(e => e.RoutePattern.RawText == route);

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_report_is_a_get_with_the_documented_permission(string route, string permission)
    {
        var endpoint = Find(route);

        Assert.Equal(["GET"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal([permission], endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null));
    }

    [Fact]
    public void The_eta_snapshot_is_anonymous_and_rate_limited_like_the_public_reads()
    {
        var endpoint = Find("/api/v1/public/eta-snapshot");

        Assert.NotNull(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal(["GET"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal("public-read", endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName);
    }

    [Fact]
    public void Part_09_has_no_write_route()
    {
        var writes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/v1/insights", StringComparison.Ordinal) || e.RoutePattern.RawText == "/api/v1/public/eta-snapshot")
            .SelectMany(e => e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods)
            .Where(m => m != "GET");

        Assert.Empty(writes);
    }

    [Fact]
    public async Task The_openapi_document_groups_the_reports_in_arabic()
    {
        using var client = factory.CreateBareClient();

        var paths = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json")).RootElement.GetProperty("paths");

        Assert.Equal("المؤشرات: اللوحة", paths.GetProperty("/api/v1/insights/dashboard").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المؤشرات: المبيعات والتحصيل", paths.GetProperty("/api/v1/insights/revenue/monthly").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المؤشرات: الأرباح والذمم", paths.GetProperty("/api/v1/insights/profit").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المؤشرات: الجودة", paths.GetProperty("/api/v1/insights/quality").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المؤشرات: التوصيل", paths.GetProperty("/api/v1/insights/delivery").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المؤشرات: لقطة التقدير العامة", paths.GetProperty("/api/v1/public/eta-snapshot").GetProperty("get").GetProperty("tags")[0].GetString());
    }
}
