using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Catalog;

/// <summary>The route table of part 03 against spec section 5: every route, its method and the permission it asks for.</summary>
[Collection(ApiCollection.Name)]
public sealed class CatalogApiSurfaceTests(ApiFactory factory)
{
    /// <summary>Method, route, permission ("anon" = anonymous, "" = any signed-in user).</summary>
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/public/products", "anon" },
        { "GET", "/api/v1/public/products/{idOrSlug}", "anon" },
        { "GET", "/api/v1/products", "" },
        { "GET", "/api/v1/products/{id:guid}", "" },
        { "POST", "/api/v1/products", "catalog.create" },
        { "PUT", "/api/v1/products/{id:guid}", "catalog.edit" },
        { "DELETE", "/api/v1/products/{id:guid}", "catalog.delete" },
        { "GET", "/api/v1/cost-profiles", "accounting.view" },
        { "GET", "/api/v1/cost-profiles/{productId:guid}", "accounting.view" },
        { "PUT", "/api/v1/cost-profiles/{productId:guid}", "accounting.edit" },
        { "DELETE", "/api/v1/cost-profiles/{productId:guid}", "accounting.delete" },
        { "GET", "/api/v1/boms", "bom.view" },
        { "GET", "/api/v1/boms/{productId:guid}", "bom.view" },
        { "PUT", "/api/v1/boms/{productId:guid}", "bom.edit" },
        { "DELETE", "/api/v1/boms/{productId:guid}", "bom.delete" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_03_exists_with_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();
        var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

        if (permission == "anon")
        {
            Assert.True(anonymous);
        }
        else
        {
            Assert.False(anonymous);
            Assert.Equal(permission.Length == 0 ? [] : [permission], policies);
        }
    }

    [Fact]
    public async Task The_openapi_document_lists_the_catalog_routes_in_arabic_groups()
    {
        using var client = factory.CreateBareClient();

        var response = await client.GetAsync("/openapi/v1.json");
        var paths = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("paths");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("الكتالوج: القراءة العامة", paths.GetProperty("/api/v1/public/products").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("الكتالوج: قوائم المواد", paths.GetProperty("/api/v1/boms/{productId}").GetProperty("put").GetProperty("tags")[0].GetString());
        Assert.Equal("الكتالوج: ملفات التكلفة", paths.GetProperty("/api/v1/cost-profiles").GetProperty("get").GetProperty("tags")[0].GetString());
    }
}
