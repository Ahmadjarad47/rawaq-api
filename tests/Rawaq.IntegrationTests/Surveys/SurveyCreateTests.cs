using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Crm;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>S21.1 to S21.7: creating a survey (from a customer, idempotent by client id), the field rules, the size warning, the colour check, the edit rules and the replace of the openings.</summary>
[Collection(ApiCollection.Name)]
public sealed class SurveyCreateTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => SurveysApi.ResetAsync(factory);

    public Task DisposeAsync() => SurveysApi.ResetAsync(factory);

    [Fact]
    public async Task S21_1_a_survey_for_an_existing_customer_without_a_name_and_phone_takes_them_from_the_customer()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var customerId = CrmSeedCatalog.CustomerId(1);
        var customer = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/customers/{customerId}");

        var response = await SurveysApi.CreateAsync(owner, SurveysApi.Body(customerId: customerId, name: null, phone: null, city: null));
        var survey = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/surveys/{SurveysApi.IdOf(survey)}", response.Headers.Location!.ToString());
        Assert.Equal(SurveysApi.Etag(survey), response.Headers.ETag!.ToString());
        Assert.Equal(SurveysApi.No(1), survey.GetProperty("no").GetString());
        Assert.Equal("draft", survey.GetProperty("status").GetString());
        Assert.Equal(customer.GetProperty("name").GetString(), survey.GetProperty("contactName").GetString());
        Assert.Equal(customer.GetProperty("phone").GetString(), survey.GetProperty("phone").GetString());
        Assert.Equal(customerId, survey.GetProperty("customerId").GetGuid());
        Assert.Equal(1, survey.GetProperty("openingsCount").GetInt32());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM numbering.counters WHERE scope = 'survey' AND year = {SurveysApi.Year()} AND value = 1"));
    }

    [Fact]
    public async Task S21_1b_a_survey_for_a_site_request_quote_takes_the_name_phone_and_city_from_the_quote()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var quote = await SalesApi.QuoteByNoAsync(owner, "Q-0002");

        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(quoteId: SalesApi.IdOf(quote), name: null, phone: null, city: null));

        Assert.Equal("منى عبدالرحمن", survey.GetProperty("contactName").GetString());
        Assert.Equal("مشرف", survey.GetProperty("city").GetString());
        Assert.Equal("Q-0002", survey.GetProperty("quoteNo").GetString());
        Assert.Equal(SalesApi.IdOf(quote), survey.GetProperty("quoteId").GetGuid());
    }

    [Fact]
    public async Task S21_2_the_same_client_id_twice_gives_the_same_survey_and_another_user_with_it_gets_a_conflict()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var other = SurveysApi.ClientWith(factory, "quotes.view", "quotes.edit");
        var clientId = Guid.NewGuid();
        var body = SurveysApi.Body(clientId: clientId);

        var first = await SurveysApi.CreateAsync(owner, body);
        var second = await SurveysApi.CreateAsync(owner, body);
        var third = await SurveysApi.CreateAsync(other, body);
        var created = await first.Content.ReadFromJsonAsync<JsonElement>();
        var again = await second.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(SurveysApi.IdOf(created), SurveysApi.IdOf(again));
        Assert.Equal(SurveysApi.Etag(created), second.Headers.ETag!.ToString());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM operations.surveys WHERE client_id = '{clientId}'"));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.surveys"));
        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Equal("Survey.ClientIdTaken", await SurveysApi.CodeOf(third));
    }

    [Fact]
    public async Task S21_2b_two_requests_with_one_client_id_at_the_same_time_make_one_survey()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var body = SurveysApi.Body(clientId: Guid.NewGuid());

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => SurveysApi.CreateAsync(owner, body)));

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM operations.surveys"));
    }

    [Theory]
    [InlineData("width", 20)]
    [InlineData("height", 1001)]
    [InlineData("qty", 0)]
    [InlineData("qty", 51)]
    [InlineData("wallDepth", 4)]
    [InlineData("wallDepth", 81)]
    public async Task S21_3_an_opening_outside_the_physical_limits_is_refused_with_its_field(string field, int value)
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var opening = SurveysApi.Opening();
        opening[field] = value;

        var response = await SurveysApi.CreateAsync(owner, SurveysApi.Body([SurveysApi.Opening(), opening]));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem.GetProperty("errors").TryGetProperty($"openings[1].{field}", out _), problem.ToString());
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM operations.surveys"));
    }

    [Fact]
    public async Task S21_3b_the_header_rules_give_failed_rules_and_a_missing_direction_or_room_is_a_field_error()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var response = await SurveysApi.CreateAsync(owner, SurveysApi.Body(name: "ا", phone: "123", address: "", visitDate: OrdersApi.DaysFromToday(800)));
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var noDirection = SurveysApi.Opening(label: " ");
        noDirection["direction"] = null;
        var fields = await SurveysApi.CreateAsync(owner, SurveysApi.Body([noDirection]));
        var fieldProblem = await fields.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Survey.Invalid", problem.GetProperty("code").GetString());
        Assert.Equal(["name", "phone", "address", "visitDate"], problem.GetProperty("failedRules").EnumerateArray().Select(r => r.GetString()!).ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, fields.StatusCode);
        Assert.True(fieldProblem.GetProperty("errors").TryGetProperty("openings[0].label", out _));
        Assert.True(fieldProblem.GetProperty("errors").TryGetProperty("openings[0].direction", out _));
    }

    [Fact]
    public async Task S21_3c_more_than_a_hundred_openings_is_refused_and_a_hundred_is_fine()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var tooMany = await SurveysApi.CreateAsync(owner, SurveysApi.Body([.. Enumerable.Range(0, 101).Select(i => (object)SurveysApi.Opening($"فتحة {i}"))]));
        var enough = await SurveysApi.CreateAsync(owner, SurveysApi.Body([.. Enumerable.Range(0, 100).Select(i => (object)SurveysApi.Opening($"فتحة {i}"))]));

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(HttpStatusCode.Created, enough.StatusCode);
        Assert.Equal(100, await factory.CountAsync("SELECT count(*) FROM operations.survey_openings"));
    }

    [Fact]
    public async Task S21_4_a_draft_keeps_a_size_above_the_settings_with_a_warning_and_the_submit_refuses_it_with_its_position()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);

        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body([SurveysApi.Opening("المدخل", 100, 230, productId: plain, color: "oak"), SurveysApi.Opening("المخزن", 300, 300)]));
        var submit = await SurveysApi.ActionAsync(owner, survey, "submit");
        var problem = await submit.Content.ReadFromJsonAsync<JsonElement>();
        var openings = survey.GetProperty("openings").EnumerateArray().ToList();

        Assert.False(openings[0].GetProperty("outOfRange").GetBoolean());
        Assert.True(openings[1].GetProperty("outOfRange").GetBoolean());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, submit.StatusCode);
        Assert.Equal("Survey.SizeOutOfRange", problem.GetProperty("code").GetString());
        Assert.Equal([2], problem.GetProperty("openings").EnumerateArray().Select(p => p.GetInt32()).ToArray());
        Assert.Equal("draft", (await SurveysApi.GetAsync(owner, SurveysApi.IdOf(survey))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task S21_4b_submitting_without_openings_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body([]));

        var submit = await SurveysApi.ActionAsync(owner, survey, "submit");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, submit.StatusCode);
        Assert.Equal("Survey.NoOpenings", await SurveysApi.CodeOf(submit));
    }

    [Fact]
    public async Task S21_5_a_colour_that_is_not_one_of_the_product_colours_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);

        var response = await SurveysApi.CreateAsync(owner, SurveysApi.Body([SurveysApi.Opening(productId: plain, color: "no-such-colour")]));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Survey.ColorNotOffered", await SurveysApi.CodeOf(response));
    }

    [Fact]
    public async Task S21_5b_an_unknown_product_customer_quote_team_or_accessory_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);

        var product = await SurveysApi.CreateAsync(owner, SurveysApi.Body([SurveysApi.Opening(productId: Guid.NewGuid())]));
        var customer = await SurveysApi.CreateAsync(owner, SurveysApi.Body(customerId: Guid.NewGuid()));
        var quote = await SurveysApi.CreateAsync(owner, SurveysApi.Body(quoteId: Guid.NewGuid()));
        var team = await SurveysApi.CreateAsync(owner, SurveysApi.Body(teamId: Guid.NewGuid()));
        var accessory = await SurveysApi.CreateAsync(owner, SurveysApi.Body([SurveysApi.Opening(productId: plain, color: "oak", accessoryCodes: ["not-an-accessory"])]));

        Assert.Equal("Survey.ProductNotFound", await SurveysApi.CodeOf(product));
        Assert.Equal("Survey.CustomerNotFound", await SurveysApi.CodeOf(customer));
        Assert.Equal("Survey.QuoteNotFound", await SurveysApi.CodeOf(quote));
        Assert.Equal("Survey.TeamNotFound", await SurveysApi.CodeOf(team));
        Assert.Equal("Survey.AccessoryNotAllowed", await SurveysApi.CodeOf(accessory));
        Assert.All(new[] { product, customer, quote, team, accessory }, r => Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode));
    }

    [Fact]
    public async Task S21_5c_an_inactive_customer_or_team_is_refused_and_an_active_team_is_kept()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var customer = await CrmApi.CreateCustomerAsync(owner, CrmApi.NewCustomer("عميل معطل", "individual", "9966 1100"));
        await CrmApi.UpdateCustomerAsync(owner, customer, ("status", "inactive"));
        var inactiveTeam = Guid.NewGuid();
        await factory.ExecuteAsync($"INSERT INTO operations.teams (id, name, kind, active, created_at) VALUES ('{inactiveTeam}', 'فريق متوقف', 'installation', false, now())");
        var activeTeam = Guid.Parse(await factory.ScalarAsync("SELECT id FROM operations.teams WHERE active ORDER BY name LIMIT 1"));

        var byCustomer = await SurveysApi.CreateAsync(owner, SurveysApi.Body(customerId: CrmApi.IdOf(customer)));
        var byTeam = await SurveysApi.CreateAsync(owner, SurveysApi.Body(teamId: inactiveTeam));
        var kept = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(teamId: activeTeam));

        Assert.Equal("Survey.CustomerNotFound", await SurveysApi.CodeOf(byCustomer));
        Assert.Equal("Survey.TeamNotFound", await SurveysApi.CodeOf(byTeam));
        Assert.Equal(activeTeam, kept.GetProperty("teamId").GetGuid());
        Assert.False(string.IsNullOrEmpty(kept.GetProperty("teamName").GetString()));
        await factory.ExecuteAsync($"DELETE FROM operations.surveys; DELETE FROM operations.teams WHERE id = '{inactiveTeam}'");
    }

    [Fact]
    public async Task S21_6_a_submitted_survey_cannot_be_edited_until_it_is_sent_back_to_a_draft()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening(productId: plain, color: "oak"));

        var refused = await SurveysApi.UpdateAsync(owner, submitted, SurveysApi.Body(notes: "ملاحظة"));
        var reopened = await SurveysApi.ActionOkAsync(owner, submitted, "reopen");
        var allowed = await SurveysApi.UpdateAsync(owner, reopened, SurveysApi.Body(notes: "ملاحظة"));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("Survey.NotEditable", await SurveysApi.CodeOf(refused));
        Assert.Equal("draft", reopened.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, reopened.GetProperty("submittedAt").ValueKind);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal("ملاحظة", (await allowed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("notes").GetString());
    }

    [Fact]
    public async Task S21_7_a_replace_updates_the_openings_it_names_adds_the_new_ones_and_drops_the_missing_ones()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(
            [SurveysApi.Opening("أ", clientId: a), SurveysApi.Opening("ب", clientId: b), SurveysApi.Opening("ج", clientId: c)]));
        var ids = survey.GetProperty("openings").EnumerateArray().ToDictionary(o => o.GetProperty("label").GetString()!, o => o.GetProperty("id").GetGuid());

        var response = await SurveysApi.UpdateAsync(owner, survey, SurveysApi.Body(
            [SurveysApi.Opening("ب جديد", 100, 220, "right-in", clientId: b), SurveysApi.Opening("أ جديد", 95, 215, clientId: a), SurveysApi.Opening("د", clientId: Guid.NewGuid())]));
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        var openings = updated.GetProperty("openings").EnumerateArray().ToList();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(SurveysApi.Etag(survey), response.Headers.ETag!.ToString());
        Assert.Equal(["ب جديد", "أ جديد", "د"], openings.Select(o => o.GetProperty("label").GetString()!).ToArray());
        Assert.Equal([1, 2, 3], openings.Select(o => o.GetProperty("position").GetInt32()).ToArray());
        Assert.Equal(ids["ب"], openings[0].GetProperty("id").GetGuid());
        Assert.Equal(ids["أ"], openings[1].GetProperty("id").GetGuid());
        Assert.Equal((100, 220, "right-in"), (openings[0].GetProperty("width").GetInt32(), openings[0].GetProperty("height").GetInt32(), openings[0].GetProperty("direction").GetString()));
        Assert.DoesNotContain(openings, o => o.GetProperty("id").GetGuid() == ids["ج"]);
        Assert.Equal(3, await factory.CountAsync($"SELECT count(*) FROM operations.survey_openings WHERE survey_id = '{SurveysApi.IdOf(survey)}'"));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM operations.survey_openings WHERE client_id = '{c}'"));
    }

    [Fact]
    public async Task S21_7b_a_replace_changes_the_header_and_keeps_the_number_and_the_client_id()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var clientId = Guid.NewGuid();
        var survey = await SurveysApi.CreateOkAsync(owner, SurveysApi.Body(clientId: clientId));

        var response = await SurveysApi.UpdateAsync(owner, survey, SurveysApi.Body(clientId: Guid.NewGuid(), name: "اسم جديد", address: "عنوان جديد", surveyor: "ناصر"));
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("اسم جديد", updated.GetProperty("contactName").GetString());
        Assert.Equal("عنوان جديد", updated.GetProperty("address").GetString());
        Assert.Equal("ناصر", updated.GetProperty("surveyor").GetString());
        Assert.Equal(survey.GetProperty("no").GetString(), updated.GetProperty("no").GetString());
        Assert.Equal(clientId, updated.GetProperty("clientId").GetGuid());
    }

    [Fact]
    public async Task A_missing_survey_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);

        var read = await owner.GetAsync($"{SurveysApi.Surveys}/{Guid.NewGuid()}");
        var update = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{SurveysApi.Surveys}/{Guid.NewGuid()}", "\"1\"", SurveysApi.Body());

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal("Survey.NotFound", await SurveysApi.CodeOf(read));
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
    }
}
