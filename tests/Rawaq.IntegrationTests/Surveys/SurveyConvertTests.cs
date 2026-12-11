using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>S21.8 to S21.12 and S21.18: converting a survey into quotes (the incomplete opening, the grouping, the split above ten lines, the pricing, the second conversion) and the quote list filter.</summary>
[Collection(ApiCollection.Name)]
public sealed class SurveyConvertTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SurveysApi.ResetAsync(factory);

    public Task DisposeAsync() => SurveysApi.ResetAsync(factory);

    [Fact]
    public async Task S21_8_an_opening_without_a_product_or_a_colour_blocks_the_conversion_with_its_position()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(
            owner, SurveysApi.Opening("أ", productId: plain, color: "oak"), SurveysApi.Opening("ب"), SurveysApi.Opening("ج", productId: plain), SurveysApi.Opening("د", productId: plain, color: "oak"));

        var (response, problem) = await SurveysApi.ConvertAsync(owner, submitted);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Survey.OpeningIncomplete", problem.GetProperty("code").GetString());
        Assert.Equal([2, 3], problem.GetProperty("openings").EnumerateArray().Select(p => p.GetInt32()).ToArray());
        Assert.Equal("submitted", (await SurveysApi.GetAsync(owner, SurveysApi.IdOf(submitted))).GetProperty("status").GetString());
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
    }

    [Fact]
    public async Task S21_8b_an_inactive_product_blocks_the_conversion()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (_, _, glass) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening("أ", productId: glass, color: "white"));
        await factory.ExecuteAsync($"UPDATE catalog.products SET active = false WHERE id = '{glass}'");

        var (response, problem) = await SurveysApi.ConvertAsync(owner, submitted);
        await factory.ExecuteAsync($"UPDATE catalog.products SET active = true WHERE id = '{glass}'");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Survey.OpeningIncomplete", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task S21_9_six_openings_four_of_them_identical_become_one_quote_of_three_lines()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, modern, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(
            owner,
            SurveysApi.Opening("غرفة 1", 90, 210, "left-in", plain, "oak"),
            SurveysApi.Opening("المطبخ", 100, 220, "right-in", modern, "black"),
            SurveysApi.Opening("غرفة 2", 90, 210, "right-in", plain, "oak"),
            SurveysApi.Opening("غرفة 3", 90, 210, "left-out", plain, "oak", wallDepth: 30),
            SurveysApi.Opening("غرفة 4", 90, 210, "sliding", plain, "oak"),
            SurveysApi.Opening("المدخل", 110, 240, "double", plain, "white"));

        var (response, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var quotes = body.GetProperty("quotes").EnumerateArray().ToList();
        var quote = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{quotes[0].GetProperty("id").GetGuid()}");
        var lines = quote.GetProperty("lines").EnumerateArray().ToList();
        var survey = body.GetProperty("survey");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"\"{survey.GetProperty("version").GetUInt32()}\"", response.Headers.ETag!.ToString());
        Assert.Single(quotes);
        Assert.Equal(3, quotes[0].GetProperty("lines").GetInt32());
        Assert.Equal("survey", quote.GetProperty("source").GetString());
        Assert.Equal("contacted", quote.GetProperty("status").GetString());
        Assert.Equal(3, lines.Count);
        Assert.Equal((4, 90, 210, "oak"), (lines[0].GetProperty("qty").GetInt32(), lines[0].GetProperty("width").GetInt32(), lines[0].GetProperty("height").GetInt32(), lines[0].GetProperty("color").GetString()));
        Assert.Equal((1, "black"), (lines[1].GetProperty("qty").GetInt32(), lines[1].GetProperty("color").GetString()));
        Assert.Equal((1, "white"), (lines[2].GetProperty("qty").GetInt32(), lines[2].GetProperty("color").GetString()));
        Assert.Equal(6, quote.GetProperty("doorCount").GetInt32());
        Assert.Equal("أحمد العنزي", quote.GetProperty("customerName").GetString());
        Assert.Equal("حولي", quote.GetProperty("city").GetString());
        Assert.Equal(survey.GetProperty("no").GetString(), quote.GetProperty("survey").GetProperty("no").GetString());
        Assert.Equal(SurveysApi.IdOf(survey), quote.GetProperty("survey").GetProperty("id").GetGuid());
        Assert.Contains(survey.GetProperty("no").GetString()!, quote.GetProperty("notes").GetString(), StringComparison.Ordinal);
        Assert.Contains("غرفة 3", quote.GetProperty("notes").GetString(), StringComparison.Ordinal);
        Assert.Contains("حيط 30", quote.GetProperty("notes").GetString(), StringComparison.Ordinal);

        Assert.Equal("converted", survey.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, survey.GetProperty("convertedAt").ValueKind);
        Assert.Equal([quotes[0].GetProperty("no").GetString()!], survey.GetProperty("quotes").EnumerateArray().Select(q => q.GetProperty("no").GetString()!).ToArray());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'survey' AND topic = 'surveys' AND text LIKE '%{survey.GetProperty("no").GetString()}%'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM crm.activities WHERE kind = 'quote' AND text LIKE '%{quotes[0].GetProperty("no").GetString()}%'"));
    }

    [Fact]
    public async Task S21_10_fourteen_groups_become_two_quotes_of_ten_and_four_lines_in_one_transaction()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var openings = Enumerable.Range(0, 14).Select(i => (object)SurveysApi.Opening($"وحدة {i + 1}", 80 + i, 200 + i, productId: plain, color: "oak")).ToArray();
        var submitted = await SurveysApi.SubmittedAsync(owner, openings);

        var (response, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var quotes = body.GetProperty("quotes").EnumerateArray().ToList();
        var surveyId = SurveysApi.IdOf(submitted);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([10, 4], quotes.Select(q => q.GetProperty("lines").GetInt32()).ToArray());
        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM sales.quotes WHERE survey_id = '{surveyId}'"));
        var notes = (await Task.WhenAll(quotes.Select(async q => (await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{q.GetProperty("id").GetGuid()}")).GetProperty("notes").GetString()!))).ToList();
        Assert.Contains("(1/2)", notes[0], StringComparison.Ordinal);
        Assert.Contains("(2/2)", notes[1], StringComparison.Ordinal);
        Assert.Equal(["Q-0003", "Q-0004"], quotes.Select(q => q.GetProperty("no").GetString()!).ToArray());
        Assert.Equal(2, body.GetProperty("survey").GetProperty("quotes").GetArrayLength());
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind = 'quote'"));
        Assert.Equal(14, await factory.CountAsync($"SELECT sum(qty) FROM sales.quote_lines l JOIN sales.quotes q ON q.id = l.quote_id WHERE q.survey_id = '{surveyId}'"));
    }

    [Fact]
    public async Task S21_10b_a_failure_in_the_pricing_leaves_no_quote_and_the_survey_stays_submitted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(
            owner, [.. Enumerable.Range(0, 12).Select(i => (object)SurveysApi.Opening($"وحدة {i}", 80 + i, 200, productId: plain, color: "oak"))]);

        // The colour is removed from the product after the survey was made: the pricing of the last group is refused after the first quote could have been built.
        await factory.ExecuteAsync($"UPDATE operations.survey_openings SET color = 'ghost' WHERE survey_id = '{SurveysApi.IdOf(submitted)}' AND position = 12");
        var (response, _) = await SurveysApi.ConvertAsync(owner, submitted);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM sales.quotes"));
        Assert.Equal("submitted", await factory.ScalarAsync($"SELECT status FROM operations.surveys WHERE id = '{SurveysApi.IdOf(submitted)}'"));
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM crm.activities WHERE kind IN ('quote', 'survey')"));
    }

    [Fact]
    public async Task S21_11_the_conversion_prices_like_a_designer_request_75_for_the_door_plus_the_default_accessories()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening("المدخل", 100, 230, productId: plain, color: "oak", qty: 2));

        var (_, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var quote = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{body.GetProperty("quotes")[0].GetProperty("id").GetGuid()}");
        var line = quote.GetProperty("lines")[0];

        Assert.Equal(75.0m, line.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(["handle", "hinges", "lock"], SalesApi.Codes(line).Order());
        Assert.Equal(186.000m, line.GetProperty("lineTotal").GetDecimal());
        Assert.Equal(186.000m, quote.GetProperty("total").GetDecimal());
        Assert.Equal(186.000m, body.GetProperty("quotes")[0].GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task S21_11b_no_accessories_and_a_chosen_accessory_set_are_priced_as_asked()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(
            owner,
            SurveysApi.Opening("أ", 100, 230, productId: plain, color: "oak", accessoryCodes: []),
            SurveysApi.Opening("ب", 100, 230, productId: plain, color: "oak", accessoryCodes: ["handle"]),
            SurveysApi.Opening("ج", 100, 230, productId: plain, color: "oak", accessoryCodes: ["handle"]));

        var (_, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var quote = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{body.GetProperty("quotes")[0].GetProperty("id").GetGuid()}");
        var lines = quote.GetProperty("lines").EnumerateArray().ToList();

        Assert.Equal(2, lines.Count);
        Assert.Empty(SalesApi.Codes(lines[0]));
        Assert.Equal(["handle"], SalesApi.Codes(lines[1]));
        Assert.Equal(2, lines[1].GetProperty("qty").GetInt32());
    }

    [Fact]
    public async Task S21_12_a_second_conversion_is_refused_and_makes_no_more_quotes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));
        var (first, body) = await SurveysApi.ConvertAsync(owner, submitted);

        var again = await SurveysApi.ActionAsync(owner, SurveysApi.IdOf(submitted), first.Headers.ETag!.ToString(), "convert");
        var cancel = await SurveysApi.ActionAsync(owner, SurveysApi.IdOf(submitted), first.Headers.ETag!.ToString(), "cancel");
        var reopen = await SurveysApi.ActionAsync(owner, SurveysApi.IdOf(submitted), first.Headers.ETag!.ToString(), "reopen");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Survey.AlreadyConverted", await SurveysApi.CodeOf(again));
        Assert.Equal("Survey.NotCancellable", await SurveysApi.CodeOf(cancel));
        Assert.Equal("Survey.NotSubmitted", await SurveysApi.CodeOf(reopen));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE source = 'survey'"));
        Assert.Equal(1, body.GetProperty("quotes").GetArrayLength());
    }

    [Fact]
    public async Task S21_12b_converting_a_draft_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body());

        var (response, problem) = await SurveysApi.ConvertAsync(owner, survey);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Survey.NotSubmitted", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task S21_12c_two_conversions_at_the_same_time_make_one_set_of_quotes()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => SurveysApi.ActionAsync(owner, submitted, "convert")));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.True(r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM sales.quotes WHERE source = 'survey'"));
    }

    [Fact]
    public async Task A_huge_group_continues_in_a_second_line_so_a_line_never_passes_500_doors()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, [.. Enumerable.Range(0, 11).Select(i => (object)SurveysApi.Opening($"طابق {i}", 90, 210, productId: plain, color: "oak", qty: 50))]);

        var (response, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var quote = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{body.GetProperty("quotes")[0].GetProperty("id").GetGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([500, 50], quote.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("qty").GetInt32()).ToArray());
    }

    [Fact]
    public async Task S21_18_the_quote_list_filtered_by_the_survey_source_has_only_the_survey_quotes_each_with_its_survey()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));
        var (_, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var survey = body.GetProperty("survey");

        var list = await SalesApi.QuotesAsync(owner, "source=survey&pageSize=200");
        var all = await SalesApi.QuotesAsync(owner, "pageSize=200");
        var items = list.GetProperty("items").EnumerateArray().ToList();
        var other = all.GetProperty("items").EnumerateArray().First(q => q.GetProperty("source").GetString() != "survey");
        var invalid = await owner.GetAsync("/api/v1/quotes?source=nonsense");

        Assert.Single(items);
        Assert.Equal("survey", items[0].GetProperty("source").GetString());
        Assert.Equal(survey.GetProperty("no").GetString(), items[0].GetProperty("survey").GetProperty("no").GetString());
        Assert.Equal(SurveysApi.IdOf(survey), items[0].GetProperty("survey").GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, other.GetProperty("survey").ValueKind);
        Assert.False(items[0].TryGetProperty("surveyId", out _));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task A_survey_quote_converts_to_an_order_like_any_other_quote()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak", qty: 2));
        var (_, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var quote = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{body.GetProperty("quotes")[0].GetProperty("id").GetGuid()}");

        var response = await IdentityApi.SendAsync(owner, HttpMethod.Post, $"/api/v1/quotes/{SalesApi.IdOf(quote)}/convert", SalesApi.Etag(quote));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("converted", (await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{SalesApi.IdOf(quote)}")).GetProperty("status").GetString());
    }
}
