using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Identity;

/// <summary>The route table of part 01 against spec section 7: every route, its method and the permission it asks for.</summary>
[Collection(ApiCollection.Name)]
public sealed class ApiSurfaceTests(ApiFactory factory)
{
    /// <summary>Method, route, permission ("anon" = anonymous, "" = any signed-in user).</summary>
    public static TheoryData<string, string, string> Routes => new()
    {
        { "POST", "/api/v1/auth/login", "anon" },
        { "POST", "/api/v1/auth/refresh", "anon" },
        { "POST", "/api/v1/auth/logout", "" },
        { "GET", "/api/v1/auth/me", "" },
        { "POST", "/api/v1/auth/change-password", "" },
        { "POST", "/api/v1/auth/mfa/setup", "" },
        { "POST", "/api/v1/auth/mfa/confirm", "" },
        { "POST", "/api/v1/auth/mfa/recovery-codes", "" },
        { "POST", "/api/v1/auth/mfa/disable", "" },
        { "GET", "/api/v1/auth/sessions", "" },
        { "GET", "/api/v1/permissions", "" },
        { "GET", "/api/v1/users", "users.view" },
        { "GET", "/api/v1/users/departments", "users.view" },
        { "GET", "/api/v1/users/{id:guid}", "" },
        { "POST", "/api/v1/users", "users.create" },
        { "PUT", "/api/v1/users/{id:guid}", "users.edit" },
        { "DELETE", "/api/v1/users/{id:guid}", "users.delete" },
        { "POST", "/api/v1/users/{id:guid}/suspend", "users.edit" },
        { "POST", "/api/v1/users/{id:guid}/activate", "users.edit" },
        { "POST", "/api/v1/users/{id:guid}/unlock", "users.edit" },
        { "POST", "/api/v1/users/{id:guid}/reset-password", "users.edit" },
        { "PUT", "/api/v1/users/{id:guid}/force-password-change", "users.edit" },
        { "PUT", "/api/v1/users/{id:guid}/mfa", "users.edit" },
        { "PUT", "/api/v1/users/{id:guid}/permission-overrides", "users.approve" },
        { "GET", "/api/v1/users/export", "users.export" },
        { "GET", "/api/v1/sessions", "users.view" },
        { "DELETE", "/api/v1/sessions/{id:guid}", "users.edit" },
        { "POST", "/api/v1/users/{id:guid}/sessions/revoke-all", "users.edit" },
        { "GET", "/api/v1/roles", "users.view" },
        { "GET", "/api/v1/roles/{id:guid}", "users.view" },
        { "POST", "/api/v1/roles", "users.approve" },
        { "PUT", "/api/v1/roles/{id:guid}", "users.approve" },
        { "POST", "/api/v1/roles/{id:guid}/duplicate", "users.approve" },
        { "DELETE", "/api/v1/roles/{id:guid}", "users.approve" },
        { "GET", "/api/v1/audit", "users.view" },
        { "GET", "/api/v1/audit/export", "users.export" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_01_exists_with_the_documented_permission(string method, string route, string permission)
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
    public void Only_the_documented_routes_are_anonymous_under_api_v1()
    {
        var anonymous = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/v1/", StringComparison.Ordinal) && e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!)
            .Order(StringComparer.Ordinal)
            .ToList();

        // Each part appends its routes at the end of the list; the comparison is on the sorted lists.
        Assert.Equal(
            ((string[])["/api/v1/analytics/stream", "/api/v1/auth/login", "/api/v1/auth/refresh", "/api/v1/events/stream", "/api/v1/probe/login", "/api/v1/probe/public", "/api/v1/public/analytics/hits", "/api/v1/public/doors/{token}", "/api/v1/public/doors/{token}/service-requests", "/api/v1/public/eta-snapshot", "/api/v1/public/master-data", "/api/v1/public/products", "/api/v1/public/products/{idOrSlug}", "/api/v1/public/quotes", "/api/v1/public/reviews", "/api/v1/public/reviews/{token}", "/api/v1/public/reviews/{token}", "/api/v1/public/track/lookup", "/api/v1/public/track/{token}",
                // part 15: the customer photos on a door request and a review, and their limits
                "/api/v1/public/doors/{token}/photos", "/api/v1/public/files/limits", "/api/v1/public/reviews/{token}/photos",
                // part 28: the product photos and models by their hashed URL, and the share image of a product
                "/api/v1/public/media/{id:guid}/{hash8}/{variant}", "/api/v1/public/products/{slug}/cover.jpg"]).Order(StringComparer.Ordinal),
            anonymous);
    }

    [Fact]
    public async Task The_openapi_document_is_generated_and_lists_the_identity_routes_in_arabic_groups()
    {
        using var client = factory.CreateBareClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = JsonElement.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/auth/login", out _));
        Assert.True(paths.TryGetProperty("/api/v1/users/{id}/permission-overrides", out _));
        Assert.True(paths.TryGetProperty("/api/v1/roles/{id}/duplicate", out _));
        Assert.Equal("الهوية: الدخول والجلسة", paths.GetProperty("/api/v1/auth/login").GetProperty("post").GetProperty("tags")[0].GetString());
    }
}
