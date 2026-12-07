using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Crm;

/// <summary>The route table of part 04 against spec section 5: every route, its method and the permission it asks for.</summary>
[Collection(ApiCollection.Name)]
public sealed class CrmApiSurfaceTests(ApiFactory factory)
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/customers", "customers.view" },
        { "GET", "/api/v1/customers/options", "customers.view" },
        { "GET", "/api/v1/customers/{id:guid}", "customers.view" },
        { "GET", "/api/v1/customers/{id:guid}/stats", "customers.view" },
        { "POST", "/api/v1/customers", "customers.create" },
        { "PUT", "/api/v1/customers/{id:guid}", "customers.edit" },
        { "DELETE", "/api/v1/customers/{id:guid}", "customers.delete" },
        { "GET", "/api/v1/customers/export", "customers.export" },
        { "GET", "/api/v1/contacts", "contacts.view" },
        { "GET", "/api/v1/contacts/{id:guid}", "contacts.view" },
        { "POST", "/api/v1/contacts", "contacts.create" },
        { "PUT", "/api/v1/contacts/{id:guid}", "contacts.edit" },
        { "DELETE", "/api/v1/contacts/{id:guid}", "contacts.delete" },
        { "GET", "/api/v1/contacts/export", "contacts.export" },
        { "GET", "/api/v1/activities", "dashboard.view" },
        { "GET", "/api/v1/activities/{id:guid}", "dashboard.view" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_04_exists_with_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();

        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal([permission], policies);
    }

    [Fact]
    public async Task The_openapi_document_lists_the_crm_routes_in_arabic_groups()
    {
        using var client = factory.CreateBareClient();

        var paths = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json")).RootElement.GetProperty("paths");

        Assert.Equal("العملاء", paths.GetProperty("/api/v1/customers").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("جهات الاتصال", paths.GetProperty("/api/v1/contacts").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("سجل النشاط", paths.GetProperty("/api/v1/activities").GetProperty("get").GetProperty("tags")[0].GetString());
    }
}
