using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Documents;

/// <summary>
/// Writes the sample files the owner looks at (docs/modules/samples) from the real API and the seeded data. It does nothing unless the environment variable
/// <c>RAWAQ_SAMPLES_DIR</c> names a folder: <c>RAWAQ_SAMPLES_DIR=docs/modules/samples dotnet test --filter SampleDocumentsTests</c>.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SampleDocumentsTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetOrdersAsync();

    public Task DisposeAsync() => factory.ResetOrdersAsync();

    [Fact]
    public async Task Write_the_sample_documents_when_asked()
    {
        if (Environment.GetEnvironmentVariable("RAWAQ_SAMPLES_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var items = new object[]
        {
            OrdersApi.Item(products.Plain, 8, 145m, "white"),
            OrdersApi.Item(products.Modern, 4, 130m, "black", 80, 210),
            OrdersApi.Item(products.Glass, 2, 420m, "white", 110, 240),
        };
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), items, "مشروع فلل صباح الأحمد — بلوك 4"));
        var id = OrdersApi.IdOf(order);

        await Save(folder, "proforma.pdf", await DocumentsApi.InvoicePdfAsync(owner, id));
        var issued = await DocumentsApi.IssueAsync(owner, id, OrdersApi.Etag(order));
        var paid = await OrdersApi.PayAsync(owner, id, OrdersApi.EtagOf(issued), 1000, method: "knet");
        var paid2 = await OrdersApi.PayAsync(owner, id, OrdersApi.EtagOf(paid), 520.250m, method: "transfer");
        await Save(folder, "invoice-ar.pdf", await DocumentsApi.InvoicePdfAsync(owner, id));
        await Save(folder, "invoice-en.pdf", await DocumentsApi.InvoicePdfAsync(owner, id, "en"));
        var payments = (await DocumentsApi.JsonAsync(paid2)).GetProperty("payments");
        await Save(folder, "receipt-ar.pdf", await DocumentsApi.ReceiptPdfAsync(owner, id, payments[1].GetProperty("id").GetGuid()));
        await Save(folder, "receipt-en.pdf", await DocumentsApi.ReceiptPdfAsync(owner, id, payments[0].GetProperty("id").GetGuid(), "en"));

        var cancelled = await OrdersApi.CancelAsync(owner, id, OrdersApi.EtagOf(paid2));
        Assert.True(cancelled.IsSuccessStatusCode);
        await Save(folder, "cancelled.pdf", await DocumentsApi.InvoicePdfAsync(owner, id));

        var export = await owner.GetAsync("/api/v1/orders/export?format=xlsx&sort=newest");
        await Save(folder, "orders.xlsx", export);
    }

    private static async Task Save(string folder, string name, HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, name);
        await File.WriteAllBytesAsync(Path.Combine(folder, name), await response.Content.ReadAsByteArrayAsync());
    }
}
