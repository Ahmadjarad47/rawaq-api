using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>Spec 21 section 7: the four development surveys (a draft with an opening out of range, a submitted one with 6 openings, a big one with 14 groups, a converted one with its quote).</summary>
[Collection(ApiCollection.Name)]
public sealed class SurveySeedTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SurveysApi.ResetAsync(factory);

    public Task DisposeAsync() => SurveysApi.ResetAsync(factory);

    [Fact]
    public async Task The_development_seed_makes_four_surveys_once_and_the_big_one_splits_into_two_quotes()
    {
        await factory.Services.SeedSurveysAsync();
        await factory.Services.SeedSurveysAsync();
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var list = (await SurveysApi.ListAsync(owner)).GetProperty("items").EnumerateArray().ToDictionary(s => s.GetProperty("no").GetString()!);
        var draft = await SurveysApi.GetAsync(owner, SurveysApi.IdOf(list[SurveysApi.No(1)]));
        var ready = list[SurveysApi.No(2)];
        var big = list[SurveysApi.No(3)];

        Assert.Equal(4, list.Count);
        Assert.Equal(["draft", "submitted", "submitted", "converted"], Enumerable.Range(1, 4).Select(n => list[SurveysApi.No(n)].GetProperty("status").GetString()!).ToArray());
        Assert.Contains(draft.GetProperty("openings").EnumerateArray(), o => o.GetProperty("outOfRange").GetBoolean());
        Assert.Equal((6, 6), (ready.GetProperty("openingsCount").GetInt32(), ready.GetProperty("doorCount").GetInt32()));
        Assert.Equal(14, big.GetProperty("openingsCount").GetInt32());
        Assert.Equal("Q-0003", list[SurveysApi.No(4)].GetProperty("quotes")[0].GetProperty("no").GetString());

        var (readyResponse, readyBody) = await SurveysApi.ConvertAsync(owner, await SurveysApi.GetAsync(owner, SurveysApi.IdOf(ready)));
        var (bigResponse, bigBody) = await SurveysApi.ConvertAsync(owner, await SurveysApi.GetAsync(owner, SurveysApi.IdOf(big)));

        Assert.Equal(HttpStatusCode.OK, readyResponse.StatusCode);
        Assert.Equal(3, readyBody.GetProperty("quotes")[0].GetProperty("lines").GetInt32());
        Assert.Equal(HttpStatusCode.OK, bigResponse.StatusCode);
        Assert.Equal([10, 4], bigBody.GetProperty("quotes").EnumerateArray().Select(q => q.GetProperty("lines").GetInt32()).ToArray());
        Assert.Equal(SurveysApi.No(5), await NextNumberAsync(owner));
    }

    [Fact]
    public async Task The_seed_runs_on_a_database_whose_surveys_were_emptied_but_whose_quote_Q_0003_stayed()
    {
        await factory.Services.SeedSurveysAsync();
        await factory.ExecuteAsync("DELETE FROM operations.surveys;");
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE no = 'Q-0003'"));

        await factory.Services.SeedSurveysAsync();

        Assert.Equal(4, await factory.CountAsync("SELECT count(*) FROM operations.surveys"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE no = 'Q-0003'"));
        var seeded = await factory.ScalarAsync($"SELECT q.no FROM sales.quotes q JOIN operations.surveys s ON s.id = q.survey_id WHERE s.no = '{SurveysApi.No(4)}'");
        Assert.NotEqual("Q-0003", seeded);
        Assert.StartsWith("Q-", seeded, StringComparison.Ordinal);
    }

    private static async Task<string> NextNumberAsync(HttpClient owner)
    {
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body());
        return survey.GetProperty("no").GetString()!;
    }
}
