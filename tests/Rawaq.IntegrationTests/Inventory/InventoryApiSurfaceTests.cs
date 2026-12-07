using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Events;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Inventory;

/// <summary>The route table of part 07 against its spec section 5: every route exists with the documented permission, and the OpenAPI document groups them in Arabic.</summary>
[Collection(ApiCollection.Name)]
public sealed class InventoryApiSurfaceTests(ApiFactory factory)
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/stock", "stock.view" },
        { "GET", "/api/v1/stock/summary", "stock.view" },
        { "GET", "/api/v1/stock/low", "stock.view" },
        { "GET", "/api/v1/stock/suppliers", "stock.view" },
        { "GET", "/api/v1/stock/export", "stock.export" },
        { "GET", "/api/v1/stock/{id:guid}", "stock.view" },
        { "POST", "/api/v1/stock", "stock.create" },
        { "PUT", "/api/v1/stock/{id:guid}", "stock.edit" },
        { "DELETE", "/api/v1/stock/{id:guid}", "stock.delete" },
        { "GET", "/api/v1/stock-moves", "stock.view" },
        { "POST", "/api/v1/stock-moves", "stock.edit" },
        { "GET", "/api/v1/vouchers", "vouchers.view" },
        { "GET", "/api/v1/vouchers/{id:guid}", "vouchers.view" },
        { "POST", "/api/v1/vouchers", "vouchers.create" },
        { "PUT", "/api/v1/vouchers/{id:guid}", "vouchers.edit" },
        { "POST", "/api/v1/vouchers/{id:guid}/issue", "vouchers.edit" },
        { "POST", "/api/v1/vouchers/{id:guid}/cancel", "vouchers.edit" },
        { "DELETE", "/api/v1/vouchers/{id:guid}", "vouchers.delete" },
        { "GET", "/api/v1/purchase-orders", "purchasing.view" },
        { "GET", "/api/v1/purchase-orders/summary", "purchasing.view" },
        { "GET", "/api/v1/purchase-orders/suggestions", "purchasing.view" },
        { "GET", "/api/v1/purchase-orders/{id:guid}", "purchasing.view" },
        { "POST", "/api/v1/purchase-orders", "purchasing.create" },
        { "PUT", "/api/v1/purchase-orders/{id:guid}", "purchasing.edit" },
        { "POST", "/api/v1/purchase-orders/{id:guid}/send", "purchasing.approve" },
        { "POST", "/api/v1/purchase-orders/{id:guid}/receive", "purchasing.edit" },
        { "POST", "/api/v1/purchase-orders/{id:guid}/cancel", "purchasing.edit" },
        { "DELETE", "/api/v1/purchase-orders/{id:guid}", "purchasing.delete" },
        { "POST", "/api/v1/purchase-orders/suggestions/apply", "purchasing.create" },
        { "GET", "/api/v1/boms", "bom.view" },
    };

    private RouteEndpoint Find(string method, string route) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_07_exists_with_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = Find(method, route);
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();

        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal([permission], policies);
    }

    [Fact]
    public void The_four_inventory_topics_are_broadcast_to_the_users_who_can_view_them()
    {
        Assert.Equal("stock.view", TopicPermissions.PermissionFor("stock"));
        Assert.Equal("stock.view", TopicPermissions.PermissionFor("stock-moves"));
        Assert.Equal("vouchers.view", TopicPermissions.PermissionFor("vouchers"));
        Assert.Equal("purchasing.view", TopicPermissions.PermissionFor("purchase-orders"));
    }

    [Fact]
    public async Task The_openapi_document_lists_the_inventory_routes_in_arabic_groups()
    {
        using var client = factory.CreateBareClient();

        var paths = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json")).RootElement.GetProperty("paths");

        Assert.Equal("المخزون: الأصناف", paths.GetProperty("/api/v1/stock").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المخزون: دفتر الحركات", paths.GetProperty("/api/v1/stock-moves").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المخزون: سندات الصرف", paths.GetProperty("/api/v1/vouchers").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("المشتريات: أوامر الشراء", paths.GetProperty("/api/v1/purchase-orders").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.True(paths.GetProperty("/api/v1/boms").GetProperty("get").TryGetProperty("parameters", out var parameters));
        Assert.Contains(parameters.EnumerateArray(), p => p.GetProperty("name").GetString() == "include");
    }
}
