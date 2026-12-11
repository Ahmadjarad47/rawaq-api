using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Projects;

/// <summary>S20.11 to S20.14: the contractor price list and the price check.</summary>
[Collection(ApiCollection.Name)]
public sealed class ContractorTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ProjectsApi.ResetAsync(factory);

    public Task DisposeAsync() => ProjectsApi.ResetAsync(factory);

    private static string Base(int customer = 1) => $"/api/v1/customers/{ProjectsApi.Customer(customer)}";

    private async Task<(HttpClient Owner, Guid Product, decimal Price, int Width, int Height)> ProductAsync()
    {
        var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var id = (await OrdersApi.ProductsAsync(owner)).Plain;
        var product = await IdentityApi.JsonAsync(await owner.GetAsync($"/api/v1/products/{id}"));
        return (owner, id, product.GetProperty("price").GetDecimal(), product.GetProperty("width").GetInt32(), product.GetProperty("height").GetInt32());
    }

    private static decimal Scaled(decimal price, int w, int h, int dw, int dh) =>
        (decimal)(Math.Round((double)price * Math.Pow(Math.Max(1.0, (double)w * h / ((double)dw * dh)), 0.8) * 2, MidpointRounding.AwayFromZero) / 2);

    private static object Check(Guid product, int w, int h) => new { lines = new[] { new { productId = product, width = w, height = h, qty = 2 } } };

    [Fact]
    public async Task S20_11_a_fixed_price_is_the_base_and_goes_through_the_size_factor()
    {
        var (owner, product, _, dw, dh) = await ProductAsync();
        using var _ = owner;
        var terms = await owner.PutAsJsonAsync($"{Base()}/contractor/terms", new { discountPercent = 10, defaultRetentionPercent = 5, paymentTermsDays = 30 });
        var saved = await owner.PutAsJsonAsync($"{Base()}/contractor/prices", new { prices = new[] { new { productId = product, unitPrice = 55m } } });
        Assert.Equal(HttpStatusCode.PreconditionRequired, saved.StatusCode);
        saved = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{Base()}/contractor/prices", terms.Headers.ETag!.ToString(), new { prices = new[] { new { productId = product, unitPrice = 55m } } });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var response = await owner.PostAsJsonAsync($"{Base()}/price-check", Check(product, 100, 230));
        var line = (await IdentityApi.JsonAsync(response)).GetProperty("lines")[0];

        Assert.Equal(55m, line.GetProperty("basePrice").GetDecimal());
        Assert.Equal("fixed", line.GetProperty("priceSource").GetString());
        Assert.Equal(Scaled(55m, 100, 230, dw, dh), line.GetProperty("unitPrice").GetDecimal());
    }

    [Fact]
    public async Task S20_12_without_a_fixed_price_the_discount_applies_and_without_terms_the_catalogue_price()
    {
        var (owner, product, price, dw, dh) = await ProductAsync();
        using var _ = owner;
        await owner.PutAsJsonAsync($"{Base()}/contractor/terms", new { discountPercent = 10, defaultRetentionPercent = 0, paymentTermsDays = 0 });

        var discounted = (await IdentityApi.JsonAsync(await owner.PostAsJsonAsync($"{Base()}/price-check", Check(product, dw, dh)))).GetProperty("lines")[0];
        var plain = (await IdentityApi.JsonAsync(await owner.PostAsJsonAsync($"{Base(2)}/price-check", Check(product, dw, dh)))).GetProperty("lines")[0];

        Assert.Equal(decimal.Round(price * 0.9m, 3), discounted.GetProperty("basePrice").GetDecimal());
        Assert.Equal("discount", discounted.GetProperty("priceSource").GetString());
        Assert.Equal("catalog", plain.GetProperty("priceSource").GetString());
        Assert.Equal(price, plain.GetProperty("basePrice").GetDecimal());
        Assert.Equal(Scaled(price, dw, dh, dw, dh), plain.GetProperty("unitPrice").GetDecimal());
    }

    [Fact]
    public async Task S20_13_changing_a_fixed_price_does_not_change_an_order_that_exists()
    {
        var (owner, product, _, _, _) = await ProductAsync();
        using var o = owner;
        var terms = await owner.PutAsJsonAsync($"{Base()}/contractor/terms", new { discountPercent = 0, defaultRetentionPercent = 0, paymentTermsDays = 0 });
        var saved = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{Base()}/contractor/prices", terms.Headers.ETag!.ToString(), new { prices = new[] { new { productId = product, unitPrice = 40m } } });
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(ProjectsApi.Customer(), [OrdersApi.Item(product, 2, 40m)]));

        var changed = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{Base()}/contractor/prices", saved.Headers.ETag!.ToString(), new { prices = new[] { new { productId = product, unitPrice = 99m } } });
        var after = await OrdersApi.GetAsync(owner, OrdersApi.IdOf(order));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(40m, after.GetProperty("items")[0].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(80m, after.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task S20_14_a_duplicate_product_is_400_a_missing_if_match_is_428_and_a_stale_one_is_412()
    {
        var (owner, product, _, _, _) = await ProductAsync();
        using var o = owner;
        var terms = await owner.PutAsJsonAsync($"{Base()}/contractor/terms", new { discountPercent = 0, defaultRetentionPercent = 0, paymentTermsDays = 0 });
        var etag = terms.Headers.ETag!.ToString();
        var twice = new { prices = new[] { new { productId = product, unitPrice = 10m }, new { productId = product, unitPrice = 11m } } };

        var duplicate = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{Base()}/contractor/prices", etag, twice);
        var missing = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{Base()}/contractor/prices", null, new { prices = Array.Empty<object>() });
        var stale = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{Base()}/contractor/prices", "\"1\"", new { prices = Array.Empty<object>() });
        var termsMissing = await owner.PutAsJsonAsync($"{Base()}/contractor/terms", new { discountPercent = 1, defaultRetentionPercent = 0, paymentTermsDays = 0 });
        var read = await IdentityApi.JsonAsync(await owner.GetAsync($"{Base()}/contractor"));

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal("Contractor.PriceInvalid", await IdentityApi.CodeAsync(duplicate));
        Assert.Equal(HttpStatusCode.PreconditionRequired, missing.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, termsMissing.StatusCode);
        Assert.Equal(0m, read.GetProperty("terms").GetProperty("discountPercent").GetDecimal());
        Assert.Equal(0, read.GetProperty("prices").GetArrayLength());
    }
}
