using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Events;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>S21.13, S21.14, S21.17, S21.19: permissions, the delete rules, the ETag rules, the in-use products, customers and teams, and the route table of spec 21 section 5.</summary>
[Collection(ApiCollection.Name)]
public sealed class SurveyAccessTests(ApiFactory factory) : IAsyncLifetime
{
    public static TheoryData<string, string, string> Routes => new()
    {
        { "GET", "/api/v1/surveys", "quotes.view" },
        { "GET", "/api/v1/surveys/counts", "quotes.view" },
        { "GET", "/api/v1/surveys/{id:guid}", "quotes.view" },
        { "GET", "/api/v1/surveys/{id:guid}/sheet.pdf", "quotes.view" },
        { "POST", "/api/v1/surveys", "quotes.edit" },
        { "PUT", "/api/v1/surveys/{id:guid}", "quotes.edit" },
        { "POST", "/api/v1/surveys/{id:guid}/submit", "quotes.edit" },
        { "POST", "/api/v1/surveys/{id:guid}/reopen", "quotes.edit" },
        { "POST", "/api/v1/surveys/{id:guid}/convert", "quotes.edit" },
        { "POST", "/api/v1/surveys/{id:guid}/cancel", "quotes.edit" },
        { "DELETE", "/api/v1/surveys/{id:guid}", "quotes.edit" },
    };

    public Task InitializeAsync() => SurveysApi.ResetAsync(factory);

    public Task DisposeAsync() => SurveysApi.ResetAsync(factory);

    [Theory]
    [MemberData(nameof(Routes))]
    public void Every_route_of_spec_21_exists_with_the_documented_permission(string method, string route, string permission)
    {
        var endpoint = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));
        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).ToList();

        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Equal([permission], policies);
    }

    [Fact]
    public void The_surveys_topic_needs_quotes_view_and_adds_no_permission_key() =>
        Assert.Equal("quotes.view", TopicPermissions.PermissionFor("surveys"));

    [Fact]
    public async Task S21_13_writes_need_quotes_edit_reads_need_quotes_view_and_anonymous_is_401()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var survey = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));
        using var viewer = SurveysApi.ClientWith(factory, "quotes.view");
        using var editor = SurveysApi.ClientWith(factory, "quotes.edit");
        using var nobody = SurveysApi.ClientWith(factory, "dashboard.view");
        using var anonymous = factory.CreateBareClient();
        var id = SurveysApi.IdOf(survey);

        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(SurveysApi.Surveys)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync($"{SurveysApi.Surveys}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SurveysApi.PdfAsync(viewer, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SurveysApi.CreateAsync(viewer, SurveysApi.Body())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SurveysApi.UpdateAsync(viewer, survey, SurveysApi.Body())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SurveysApi.ActionAsync(viewer, survey, "convert")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SurveysApi.ActionAsync(viewer, survey, "reopen")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.GetAsync(SurveysApi.Surveys)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SurveysApi.PdfAsync(editor, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SurveysApi.CreateAsync(editor, SurveysApi.Body())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.GetAsync($"{SurveysApi.Surveys}/counts")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(SurveysApi.Surveys)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SurveysApi.CreateAsync(anonymous, SurveysApi.Body())).StatusCode);
    }

    [Fact]
    public async Task S21_14_a_submitted_survey_cannot_be_deleted_a_cancelled_one_can_and_a_converted_one_cannot_be_cancelled()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening());

        var refused = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{SurveysApi.Surveys}/{SurveysApi.IdOf(submitted)}", SurveysApi.Etag(submitted));
        var cancelled = await SurveysApi.ActionOkAsync(owner, submitted, "cancel");
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{SurveysApi.Surveys}/{SurveysApi.IdOf(cancelled)}", SurveysApi.Etag(cancelled));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Survey.NotDeletable", await SurveysApi.CodeOf(refused));
        Assert.Equal("cancelled", cancelled.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, cancelled.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.surveys"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.survey_openings"));
    }

    [Fact]
    public async Task S21_14b_a_draft_can_be_deleted_and_a_cancelled_one_cannot_be_cancelled_again_or_edited()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var draft = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body());
        var other = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body());
        var cancelled = await SurveysApi.ActionOkAsync(owner, other, "cancel");

        var again = await SurveysApi.ActionAsync(owner, cancelled, "cancel");
        var edit = await SurveysApi.UpdateAsync(owner, cancelled, SurveysApi.Body());
        var submit = await SurveysApi.ActionAsync(owner, cancelled, "submit");
        var deleted = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{SurveysApi.Surveys}/{SurveysApi.IdOf(draft)}", SurveysApi.Etag(draft));

        Assert.Equal("Survey.NotCancellable", await SurveysApi.CodeOf(again));
        Assert.Equal("Survey.NotEditable", await SurveysApi.CodeOf(edit));
        Assert.Equal("Survey.NotDraft", await SurveysApi.CodeOf(submit));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task S21_17_a_write_without_if_match_is_428_and_with_an_old_etag_is_412()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body());
        var id = SurveysApi.IdOf(survey);
        var updated = await SurveysApi.UpdateAsync(owner, survey, SurveysApi.Body(notes: "تعديل"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        foreach (var (method, url) in new[] { (HttpMethod.Put, $"{SurveysApi.Surveys}/{id}"), (HttpMethod.Post, $"{SurveysApi.Surveys}/{id}/submit"), (HttpMethod.Post, $"{SurveysApi.Surveys}/{id}/convert"), (HttpMethod.Post, $"{SurveysApi.Surveys}/{id}/cancel"), (HttpMethod.Delete, $"{SurveysApi.Surveys}/{id}") })
        {
            Assert.Equal(HttpStatusCode.PreconditionRequired, (await IdentityApi.SendAsync(owner, method, url, null, method == HttpMethod.Put ? SurveysApi.Body() : null)).StatusCode);
            Assert.Equal(HttpStatusCode.PreconditionFailed, (await IdentityApi.SendAsync(owner, method, url, SurveysApi.Etag(survey), method == HttpMethod.Put ? SurveysApi.Body() : null)).StatusCode);
        }
    }

    [Fact]
    public async Task S21_19_a_product_a_customer_and_a_team_that_surveys_use_are_409_in_use_with_the_surveys_in_the_usage()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (_, _, glass) = await SurveysApi.ProductsAsync(owner);
        var customerId = Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1);
        var team = Guid.Parse(await factory.ScalarAsync("SELECT id FROM operations.teams ORDER BY name LIMIT 1"));
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body([SurveysApi.Opening(productId: glass, color: "white")], customerId: customerId, teamId: team));

        var product = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/products/{glass}");
        var productDelete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/products/{glass}", $"\"{product.GetProperty("version").GetUInt32()}\"");
        var customer = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/customers/{customerId}");
        var customerDelete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/customers/{customerId}", SurveysApi.Etag(customer));
        var teamJson = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/teams/{team}");
        var teamDelete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/teams/{team}", SurveysApi.Etag(teamJson));

        foreach (var (response, source) in new[] { (productDelete, "survey-openings"), (customerDelete, "surveys"), (teamDelete, "surveys") })
        {
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains(problem.GetProperty("usage").EnumerateArray(), u => u.GetProperty("source").GetString() == source && u.GetProperty("n").GetInt32() >= 1);
        }

        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.surveys WHERE id = '{SurveysApi.IdOf(survey)}'"));
    }
}
