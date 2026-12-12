using System.Net;
using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>S19.16 over the real API: the sticker sheet PDF of an order (page counts, layouts, the partial print, the refusals). The QR codes decoding is S19.17 in <see cref="StickerSheetPdfTests"/>.</summary>
[Collection(ApiCollection.Name)]
public sealed class StickerSheetApiTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => AftersalesApi.ResetAsync(factory);

    public Task DisposeAsync() => AftersalesApi.ResetAsync(factory);

    private static async Task<(HttpResponseMessage Response, byte[] Bytes, int Pages)> PdfAsync(HttpClient client, Guid orderId, string query = "")
    {
        var response = await client.GetAsync($"/api/v1/orders/{orderId}/door-units/stickers.pdf{query}");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        return (response, bytes, response.IsSuccessStatusCode ? DocumentsApi.PdfPages(bytes).Count : 0);
    }

    [Fact]
    public async Task S19_16_24_units_are_one_a4_page_25_are_two_the_thermal_layout_is_a_page_per_unit_and_an_unknown_layout_is_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id24, no24) = await AftersalesApi.InstalledManuallyAsync(owner, products, 24);
        var (id25, _) = await AftersalesApi.InstalledManuallyAsync(owner, products, 20, 5);

        var a4 = await PdfAsync(owner, id24);
        Assert.Equal(HttpStatusCode.OK, a4.Response.StatusCode);
        Assert.Equal("application/pdf", a4.Response.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(a4.Bytes, 0, 4), StringComparison.Ordinal);
        Assert.Contains($"stickers-{no24}.pdf", a4.Response.Content.Headers.ContentDisposition!.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, a4.Pages);
        Assert.Equal(1, (await PdfAsync(owner, id24, "?layout=a4-24")).Pages);
        Assert.Equal(2, (await PdfAsync(owner, id25)).Pages);
        Assert.Equal(24, (await PdfAsync(owner, id24, "?layout=label-100x60")).Pages);

        var unknown = await PdfAsync(owner, id24, "?layout=x");
        Assert.Equal(HttpStatusCode.BadRequest, unknown.Response.StatusCode);
        Assert.Equal("Document.InvalidLayout", await AftersalesApi.CodeOf(unknown.Response));
        var text = DocumentsApi.PdfText(a4.Bytes).Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains("Scanforwarranty&service", text, StringComparison.Ordinal);
        Assert.Contains($"{no24}-1-1", text, StringComparison.Ordinal);
        Assert.Contains($"{no24}-1-24", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_part_of_the_doors_can_be_printed_by_ids_and_an_order_without_doors_is_409_and_an_unknown_order_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var (id, no) = await AftersalesApi.InstalledManuallyAsync(owner, products, 3);
        var units = (await AftersalesApi.UnitsOfAsync(owner, id)).GetProperty("items").EnumerateArray().Select(AftersalesApi.IdOf).ToArray();

        var part = await PdfAsync(owner, id, $"?layout=label-100x60&unitIds={units[0]}&unitIds={units[2]}");
        Assert.Equal(2, part.Pages);
        var text = DocumentsApi.PdfText(part.Bytes).Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.Contains($"{no}-1-1", text, StringComparison.Ordinal);
        Assert.Contains($"{no}-1-3", text, StringComparison.Ordinal);
        Assert.DoesNotContain($"{no}-1-2", text, StringComparison.Ordinal);

        var fresh = await OrdersApi.CreateSimpleAsync(owner, products);
        var none = await PdfAsync(owner, OrdersApi.IdOf(fresh));
        Assert.Equal(HttpStatusCode.Conflict, none.Response.StatusCode);
        Assert.Equal("DoorUnit.NoneForOrder", await AftersalesApi.CodeOf(none.Response));
        Assert.Equal(HttpStatusCode.NotFound, (await PdfAsync(owner, Guid.NewGuid())).Response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PdfAsync(owner, id, "?cutLines=true")).Response.StatusCode);
    }
}
