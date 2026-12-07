using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Assistant;

/// <summary>The route table of part 11 against its spec section 7, and the tool catalogue against section 5.</summary>
[Collection(ApiCollection.Name)]
public sealed class AssistantApiSurfaceTests(ApiFactory factory)
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/assistant/status", "assistant.view" },
        { "GET", "/api/v1/assistant/conversations", "assistant.view" },
        { "POST", "/api/v1/assistant/conversations", "assistant.view" },
        { "GET", "/api/v1/assistant/conversations/{id:guid}", "assistant.view" },
        { "PATCH", "/api/v1/assistant/conversations/{id:guid}", "assistant.view" },
        { "DELETE", "/api/v1/assistant/conversations/{id:guid}", "assistant.view" },
        { "POST", "/api/v1/assistant/conversations/{id:guid}/messages", "assistant.view" },
        { "GET", "/api/v1/assistant/usage", "assistant.approve" },
        { "GET", "/api/v1/insights/sales", "dashboard.view" },
    };

    private RouteEndpoint Find(string method, string route) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_has_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = Find(method, route);

        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal([permission], endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null));
    }

    [Fact]
    public void Questions_are_rate_limited_per_user()
    {
        var endpoint = Find("POST", "/api/v1/assistant/conversations/{id:guid}/messages");

        Assert.Equal("assistant", endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName);
    }

    [Fact]
    public void The_sixteen_tools_of_the_spec_with_their_permissions_and_strict_schemas()
    {
        var tools = factory.Services.GetServices<IAssistantTool>().ToDictionary(t => t.Name, t => string.Join('+', t.Permissions));

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["get_dashboard_snapshot"] = "dashboard.view",
                ["get_sales"] = "dashboard.view",
                ["get_profit"] = "accounting.view",
                ["get_receivables_aging"] = "accounting.view",
                ["get_late_orders"] = "orders.view",
                ["find_orders"] = "orders.view",
                ["get_order"] = "orders.view",
                ["get_inventory"] = "stock.view",
                ["get_stock_moves"] = "stock.view",
                ["get_reorder_suggestions"] = "purchasing.view",
                ["get_purchase_orders"] = "purchasing.view",
                ["find_customers"] = "customers.view",
                ["get_production"] = "production.view",
                ["get_quality"] = "quality.view",
                ["get_delivery"] = "delivery.view",
                ["get_site_traffic"] = "dashboard.view",
            }.OrderBy(p => p.Key),
            tools.OrderBy(p => p.Key));

        foreach (var tool in factory.Services.GetServices<IAssistantTool>())
        {
            var schema = tool.InputSchema;
            Assert.Equal("object", schema.GetProperty("type").GetString());
            Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
            var properties = schema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order().ToList();
            var required = schema.GetProperty("required").EnumerateArray().Select(r => r.GetString()!).Order().ToList();
            Assert.Equal(properties, required);
            Assert.False(string.IsNullOrWhiteSpace(tool.Label));
        }
    }
}
