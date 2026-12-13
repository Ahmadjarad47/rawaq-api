using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Search;
using Rawaq.Domain.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Search;

/// <summary>The route of part 14 (no permission key of its own, spec 14 section 3) and the registered groups (read from the registrations, so parts that add groups do not break it).</summary>
[Collection(ApiCollection.Name)]
public sealed class SearchSurfaceTests(ApiFactory factory)
{
    [Fact]
    public void The_search_route_needs_a_signed_in_user_and_no_permission_key()
    {
        var endpoint = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == "/api/v1/search" && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains("GET"));

        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();

        Assert.Empty(policies);
        Assert.NotEmpty(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>());
    }

    [Fact]
    public void Every_group_has_a_known_view_key_a_unique_name_and_the_twelve_groups_of_spec_14_are_there()
    {
        using var scope = factory.Services.CreateScope();
        var sources = scope.ServiceProvider.GetServices<ISearchSource>().ToList();

        Assert.All(sources, s => Assert.True(Permissions.IsKnown(s.Permission) && s.Permission.EndsWith(".view", StringComparison.Ordinal), s.Type));
        Assert.Equal(sources.Count, sources.Select(s => s.Type).Distinct().Count());
        Assert.Subset(
            sources.Select(s => s.Type).ToHashSet(),
            new HashSet<string> { "orders", "quotes", "customers", "contacts", "products", "stock-items", "purchase-orders", "vouchers", "surveys", "projects", "service-tickets", "door-units" });
    }
}
