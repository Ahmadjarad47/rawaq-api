using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.MasterData;

/// <summary>The route table of part 02 against spec section 5: every route, its method and the permission it asks for.</summary>
[Collection(ApiCollection.Name)]
public sealed class MasterDataApiSurfaceTests(ApiFactory factory)
{
    /// <summary>Method, route, permission ("anon" = anonymous, "" = any signed-in user).</summary>
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/public/master-data", "anon" },
        { "GET", "/api/v1/lookups", "" },
        { "GET", "/api/v1/lookups/{id:guid}", "" },
        { "GET", "/api/v1/lookups/usage", "setup.view" },
        { "POST", "/api/v1/lookups", "setup.create" },
        { "PUT", "/api/v1/lookups/{id:guid}", "setup.edit" },
        { "DELETE", "/api/v1/lookups/{id:guid}", "setup.delete" },
        { "PUT", "/api/v1/lookups/reorder", "setup.edit" },
        { "GET", "/api/v1/settings", "" },
        { "PUT", "/api/v1/settings/sizes", "setup.edit" },
        { "PUT", "/api/v1/settings/contact", "setup.edit" },
        { "PUT", "/api/v1/settings/production", "setup.edit" },
        { "GET", "/api/v1/site-projects", "" },
        { "POST", "/api/v1/site-projects", "setup.create" },
        { "PUT", "/api/v1/site-projects/{id:guid}", "setup.edit" },
        { "DELETE", "/api/v1/site-projects/{id:guid}", "setup.delete" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_02_exists_with_the_documented_permission(string method, string route, string permission)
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
    public async Task The_openapi_document_lists_the_master_data_routes_in_arabic_groups()
    {
        using var client = factory.CreateBareClient();

        var response = await client.GetAsync("/openapi/v1.json");
        var paths = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("paths");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("البيانات الأساسية: القراءة العامة", paths.GetProperty("/api/v1/public/master-data").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("البيانات الأساسية: الإعدادات", paths.GetProperty("/api/v1/settings/production").GetProperty("put").GetProperty("tags")[0].GetString());
        Assert.True(paths.TryGetProperty("/api/v1/lookups/reorder", out _));
    }
}
