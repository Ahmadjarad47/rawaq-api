using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>The list, the counters and the filters of the surveys screen (spec 21 section 5).</summary>
[Collection(ApiCollection.Name)]
public sealed class SurveyQueryTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SurveysApi.ResetAsync(factory);

    public Task DisposeAsync() => SurveysApi.ResetAsync(factory);

    [Fact]
    public async Task The_list_has_the_counts_the_team_and_the_quotes_and_the_filters_narrow_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var team = Guid.Parse(await factory.ScalarAsync("SELECT id FROM operations.teams ORDER BY name LIMIT 1"));
        var today = OrdersApi.Today();
        var draft = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body([SurveysApi.Opening(qty: 3), SurveysApi.Opening("ب", qty: 2)], name: "سالم الدوسري", phone: "+965 9911 2233", address: "المنقف", visitDate: today, teamId: team));
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));
        var converted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));
        var (_, convertBody) = await SurveysApi.ConvertAsync(owner, converted);
        var cancelled = await SurveysApi.ActionOkAsync(owner, await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(visitDate: today)), "cancel");

        var all = await SurveysApi.ListAsync(owner);
        var counts = await owner.GetFromJsonAsync<JsonElement>($"{SurveysApi.Surveys}/counts");
        var byStatus = await SurveysApi.ListAsync(owner, "status=converted");
        var byTeam = await SurveysApi.ListAsync(owner, $"teamId={team}");
        var byName = await SurveysApi.ListAsync(owner, "q=" + Uri.EscapeDataString("الدوسري"));
        var byPhone = await SurveysApi.ListAsync(owner, "q=99112233");
        var byNo = await SurveysApi.ListAsync(owner, "q=" + SurveysApi.No(2).ToLowerInvariant());
        var byDate = await SurveysApi.ListAsync(owner, $"from={today}&to={today}");
        var row = all.GetProperty("items").EnumerateArray().Single(s => SurveysApi.IdOf(s) == SurveysApi.IdOf(draft));
        var convertedRow = byStatus.GetProperty("items").EnumerateArray().Single();

        Assert.Equal(4, all.GetProperty("total").GetInt32());
        Assert.Equal((4, 1, 1, 1, 1, 1), (counts.GetProperty("all").GetInt32(), counts.GetProperty("draft").GetInt32(), counts.GetProperty("submitted").GetInt32(), counts.GetProperty("converted").GetInt32(), counts.GetProperty("cancelled").GetInt32(), counts.GetProperty("today").GetInt32()));
        Assert.Equal((2, 5, "draft"), (row.GetProperty("openingsCount").GetInt32(), row.GetProperty("doorCount").GetInt32(), row.GetProperty("status").GetString()));
        Assert.False(string.IsNullOrEmpty(row.GetProperty("teamName").GetString()));
        Assert.Equal(SurveysApi.IdOf(converted), SurveysApi.IdOf(convertedRow));
        Assert.Equal(convertBody.GetProperty("quotes")[0].GetProperty("no").GetString(), convertedRow.GetProperty("quotes")[0].GetProperty("no").GetString());
        Assert.Equal(0, row.GetProperty("quotes").GetArrayLength());
        Assert.Equal([SurveysApi.IdOf(draft)], byTeam.GetProperty("items").EnumerateArray().Select(SurveysApi.IdOf).ToArray());
        Assert.Equal([SurveysApi.IdOf(draft)], byName.GetProperty("items").EnumerateArray().Select(SurveysApi.IdOf).ToArray());
        Assert.Equal([SurveysApi.IdOf(draft)], byPhone.GetProperty("items").EnumerateArray().Select(SurveysApi.IdOf).ToArray());
        Assert.Equal([SurveysApi.IdOf(submitted)], byNo.GetProperty("items").EnumerateArray().Select(SurveysApi.IdOf).ToArray());
        Assert.Equal(2, byDate.GetProperty("total").GetInt32());
        Assert.Equal("cancelled", cancelled.GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_bad_status_sort_or_date_range_is_a_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{SurveysApi.Surveys}?status=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{SurveysApi.Surveys}?sort=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync($"{SurveysApi.Surveys}?from=2026-12-10&to=2026-12-01")).StatusCode);
    }

    [Fact]
    public async Task Creating_and_converting_a_survey_publish_surveys_and_quotes_events()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        await factory.ExecuteAsync("TRUNCATE outbox.messages");

        var survey = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));
        await SurveysApi.ConvertAsync(owner, survey);

        Assert.True(await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE payload::text LIKE '%surveys%'") >= 2);
        Assert.True(await factory.CountAsync("SELECT count(*) FROM outbox.messages WHERE payload::text LIKE '%quotes%'") >= 1);
    }
}
