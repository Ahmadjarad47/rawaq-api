using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Events;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Operations;

/// <summary>The route table of part 08 against its spec section 5: every route exists with the documented permission, and the OpenAPI document groups them in Arabic.</summary>
[Collection(ApiCollection.Name)]
public sealed class OperationsApiSurfaceTests(ApiFactory factory)
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/stations", "production.view" },
        { "GET", "/api/v1/stations/{id:guid}", "production.view" },
        { "POST", "/api/v1/stations", "production.create" },
        { "PUT", "/api/v1/stations/{id:guid}", "production.edit" },
        { "DELETE", "/api/v1/stations/{id:guid}", "production.delete" },
        { "GET", "/api/v1/production/load", "production.view" },
        { "GET", "/api/v1/production/queue", "production.view" },
        { "GET", "/api/v1/quality/queue", "quality.view" },
        { "GET", "/api/v1/quality/checklist", "quality.view" },
        { "GET", "/api/v1/inspections", "quality.view" },
        { "GET", "/api/v1/inspections/{id:guid}", "quality.view" },
        { "POST", "/api/v1/inspections", "quality.create" },
        { "GET", "/api/v1/teams", "delivery.view" },
        { "GET", "/api/v1/teams/{id:guid}", "delivery.view" },
        { "POST", "/api/v1/teams", "delivery.create" },
        { "PUT", "/api/v1/teams/{id:guid}", "delivery.edit" },
        { "DELETE", "/api/v1/teams/{id:guid}", "delivery.delete" },
        { "GET", "/api/v1/jobs", "delivery.view" },
        { "GET", "/api/v1/jobs/{id:guid}", "delivery.view" },
        { "GET", "/api/v1/jobs/ready-to-schedule", "delivery.view" },
        { "POST", "/api/v1/jobs", "delivery.create" },
        { "PUT", "/api/v1/jobs/{id:guid}", "delivery.edit" },
        { "POST", "/api/v1/jobs/{id:guid}/status", "delivery.edit" },
        { "DELETE", "/api/v1/jobs/{id:guid}", "delivery.delete" },
    };

    private RouteEndpoint Find(string method, string route) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_08_exists_with_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = Find(method, route);
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();

        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal([permission], policies);
    }

    [Fact]
    public void An_inspection_has_no_edit_or_delete_route()
    {
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/v1/inspections", StringComparison.Ordinal))
            .SelectMany(e => e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Select(m => $"{m} {e.RoutePattern.RawText}"))
            .Order()
            .ToList();

        Assert.Equal(["GET /api/v1/inspections", "GET /api/v1/inspections/{id:guid}", "POST /api/v1/inspections"], routes);
    }

    [Fact]
    public void The_operations_topics_are_broadcast_to_the_users_who_can_view_them()
    {
        Assert.Equal("production.view", TopicPermissions.PermissionFor("stations"));
        Assert.Equal("quality.view", TopicPermissions.PermissionFor("inspections"));
        Assert.Equal("delivery.view", TopicPermissions.PermissionFor("teams"));
        Assert.Equal("delivery.view", TopicPermissions.PermissionFor("jobs"));
    }

    [Fact]
    public async Task The_openapi_document_lists_the_operations_routes_in_arabic_groups()
    {
        using var client = factory.CreateBareClient();

        var paths = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json")).RootElement.GetProperty("paths");

        Assert.Equal("الإنتاج: المحطات", paths.GetProperty("/api/v1/stations").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("الإنتاج: الحمل والطابور", paths.GetProperty("/api/v1/production/load").GetProperty("get").GetProperty("tags")[0].GetString());
        Assert.Equal("الجودة: الفحوصات", paths.GetProperty("/api/v1/inspections").GetProperty("post").GetProperty("tags")[0].GetString());
        Assert.Equal("التوصيل: المهام", paths.GetProperty("/api/v1/jobs/{id}/status").GetProperty("post").GetProperty("tags")[0].GetString());
        Assert.Equal("التوصيل: الفرق", paths.GetProperty("/api/v1/teams").GetProperty("get").GetProperty("tags")[0].GetString());
    }
}
