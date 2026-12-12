using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Projects;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Surveys;

/// <summary>S21.11 with part 20 (spec 21 R13): a survey of a contractor customer is priced from the contractor list when it is converted into quotes.</summary>
[Collection(ApiCollection.Name)]
public sealed class SurveyContractorPricingTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ResetAsync();

    public Task DisposeAsync() => ResetAsync();

    private async Task ResetAsync()
    {
        await ProjectsApi.ResetAsync(factory);
        await factory.ExecuteAsync("DELETE FROM operations.surveys; DELETE FROM numbering.counters WHERE scope = 'survey';");
    }

    private static decimal Scaled(decimal price, int w, int h, int dw, int dh) =>
        (decimal)(Math.Round((double)price * Math.Pow(Math.Max(1.0, (double)w * h / ((double)dw * dh)), 0.8) * 2, MidpointRounding.AwayFromZero) / 2);

    private async Task<(HttpClient Owner, Guid Product, decimal Price, int Width, int Height)> ProductAsync()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var (plain, _, _) = await SurveysApi.ProductsAsync(owner);
        var product = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/products/{plain}"));
        return (owner, plain, product.GetProperty("price").GetDecimal(), product.GetProperty("width").GetInt32(), product.GetProperty("height").GetInt32());
    }

    private static async Task<JsonElement> ConvertedLineAsync(HttpClient owner, Guid customerId, Guid product, int width, int height)
    {
        var survey = await SurveysApi.CreateOkAsync(
            owner, SurveysApi.Body([SurveysApi.Opening("المدخل", width, height, productId: product, color: "oak", qty: 2)], customerId: customerId));
        var submitted = await SurveysApi.SubmitAsync(owner, survey);
        var (response, body) = await SurveysApi.ConvertAsync(owner, submitted);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{body.GetProperty("quotes")[0].GetProperty("id").GetGuid()}");
        return quote.GetProperty("lines")[0];
    }

    [Fact]
    public async Task S21_11c_a_contractor_with_a_fixed_price_gets_it_as_the_base_through_the_size_factor_and_accessories_are_not_discounted()
    {
        var (owner, product, _, dw, dh) = await ProductAsync();
        using var _ = owner;
        var customer = ProjectsApi.Customer();
        var terms = await owner.PutAsJsonAsync($"/api/v1/customers/{customer}/contractor/terms", new { discountPercent = 10, defaultRetentionPercent = 0, paymentTermsDays = 0 });
        var saved = await IdentityApi.SendAsync(
            owner, HttpMethod.Put, $"/api/v1/customers/{customer}/contractor/prices", terms.Headers.ETag!.ToString(), new { prices = new[] { new { productId = product, unitPrice = 55m } } });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var line = await ConvertedLineAsync(owner, customer, product, 100, 230);

        Assert.Equal(Scaled(55m, 100, 230, dw, dh), line.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(["handle", "hinges", "lock"], SalesApi.Codes(line).Order());
        Assert.Equal(18m, line.GetProperty("accessoriesPerDoor").GetDecimal());
    }

    [Fact]
    public async Task S21_11d_without_a_fixed_price_the_discount_applies_and_a_customer_without_terms_pays_the_catalogue_price()
    {
        var (owner, product, price, dw, dh) = await ProductAsync();
        using var _ = owner;
        await owner.PutAsJsonAsync($"/api/v1/customers/{ProjectsApi.Customer()}/contractor/terms", new { discountPercent = 10, defaultRetentionPercent = 0, paymentTermsDays = 0 });

        var discounted = await ConvertedLineAsync(owner, ProjectsApi.Customer(), product, dw, dh);
        var plain = await ConvertedLineAsync(owner, ProjectsApi.Customer(2), product, dw, dh);

        Assert.Equal(Scaled(decimal.Round(price * 0.9m, 3), dw, dh, dw, dh), discounted.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(Scaled(price, dw, dh, dw, dh), plain.GetProperty("unitPrice").GetDecimal());
    }

    [Fact]
    public async Task S21_11e_a_survey_without_a_customer_keeps_the_catalogue_price_even_when_a_contractor_has_a_list()
    {
        var (owner, product, price, dw, dh) = await ProductAsync();
        using var _ = owner;
        var terms = await owner.PutAsJsonAsync($"/api/v1/customers/{ProjectsApi.Customer()}/contractor/terms", new { discountPercent = 0, defaultRetentionPercent = 0, paymentTermsDays = 0 });
        await IdentityApi.SendAsync(
            owner, HttpMethod.Put, $"/api/v1/customers/{ProjectsApi.Customer()}/contractor/prices", terms.Headers.ETag!.ToString(), new { prices = new[] { new { productId = product, unitPrice = 10m } } });
        var submitted = await SurveysApi.SubmittedAsync(owner, SurveysApi.Opening("المدخل", dw, dh, productId: product, color: "oak"));

        var (_, body) = await SurveysApi.ConvertAsync(owner, submitted);
        var quote = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/quotes/{body.GetProperty("quotes")[0].GetProperty("id").GetGuid()}");

        Assert.Equal(Scaled(price, dw, dh, dw, dh), quote.GetProperty("lines")[0].GetProperty("unitPrice").GetDecimal());
    }
}
