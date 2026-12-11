using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Projects;

/// <summary>The route table of part 20 against its spec section 3 and 5 (no new permission key).</summary>
[Collection(ApiCollection.Name)]
public sealed class ProjectsApiSurfaceTests(ApiFactory factory)
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/contract-projects", "orders.view" },
        { "GET", "/api/v1/contract-projects/{id:guid}", "orders.view" },
        { "POST", "/api/v1/contract-projects", "orders.create" },
        { "PUT", "/api/v1/contract-projects/{id:guid}", "orders.edit" },
        { "POST", "/api/v1/contract-projects/{id:guid}/handover", "orders.edit" },
        { "POST", "/api/v1/contract-projects/{id:guid}/release-retention", "accounting.create" },
        { "POST", "/api/v1/contract-projects/{id:guid}/close", "orders.edit" },
        { "POST", "/api/v1/contract-projects/{id:guid}/reopen", "orders.edit" },
        { "DELETE", "/api/v1/contract-projects/{id:guid}", "orders.delete" },
        { "GET", "/api/v1/customers/{id:guid}/contractor", "orders.view" },
        { "PUT", "/api/v1/customers/{id:guid}/contractor/terms", "orders.edit" },
        { "PUT", "/api/v1/customers/{id:guid}/contractor/prices", "orders.edit" },
        { "POST", "/api/v1/customers/{id:guid}/price-check", "orders.view" },
        { "GET", "/api/v1/customers/{id:guid}/statement", "orders.view" },
        { "GET", "/api/v1/customers/{id:guid}/statement.pdf", "orders.view" },
        { "GET", "/api/v1/customers/{id:guid}/statement.xlsx", "orders.export" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_20_exists_with_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();

        Assert.Equal([permission], policies);
    }
}
