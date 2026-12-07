using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Sales;

/// <summary>The route table of part 05 against spec section 5 (the convert route comes with part 06).</summary>
[Collection(ApiCollection.Name)]
public sealed class SalesApiSurfaceTests(ApiFactory factory)
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "POST", "/api/v1/public/quotes", "anon" },
        { "GET", "/api/v1/quotes", "quotes.view" },
        { "GET", "/api/v1/quotes/counts", "quotes.view" },
        { "GET", "/api/v1/quotes/{id:guid}", "quotes.view" },
        { "PATCH", "/api/v1/quotes/{id:guid}/status", "quotes.edit" },
        { "DELETE", "/api/v1/quotes/{id:guid}", "quotes.delete" },
    };

    private RouteEndpoint Find(string method, string route) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_05_exists_with_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = Find(method, route);
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();
        var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

        if (permission == "anon")
        {
            Assert.True(anonymous);
        }
        else
        {
            Assert.False(anonymous);
            Assert.Equal([permission], policies);
        }
    }

    [Fact]
    public void The_public_route_is_rate_limited_with_the_public_write_policy_and_has_a_32_kb_limit()
    {
        var endpoint = Find("POST", "/api/v1/public/quotes");

        Assert.Equal("public-write", endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName);
        Assert.Equal(32 * 1024, endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()!.MaxRequestBodySize);
    }

    [Fact]
    public async Task The_openapi_document_lists_the_quote_routes_in_arabic_groups()
    {
        using var client = factory.CreateBareClient();

        var paths = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json")).RootElement.GetProperty("paths");

        Assert.Equal("عروض الأسعار", paths.GetProperty("/api/v1/quotes").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("عروض الأسعار: الإرسال العام", paths.GetProperty("/api/v1/public/quotes").GetProperty("post").GetProperty("tags")[0].GetString());
    }
}
