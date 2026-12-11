using Rawaq.IntegrationTests.Documents;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;

namespace Rawaq.IntegrationTests.Projects;

/// <summary>
/// Writes the statement sample files the owner looks at (docs/modules/samples) from the real API. It does nothing unless the environment variable <c>RAWAQ_SAMPLES_DIR</c> names a folder:
/// <c>RAWAQ_SAMPLES_DIR=docs/modules/samples dotnet test --filter SampleStatementTests</c>.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SampleStatementTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => ProjectsApi.ResetAsync(factory);

    public Task DisposeAsync() => ProjectsApi.ResetAsync(factory);

    [Fact]
    public async Task Write_the_statement_samples_when_asked()
    {
        if (Environment.GetEnvironmentVariable("RAWAQ_SAMPLES_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var products = await OrdersApi.ProductsAsync(owner);
        var customer = await ProjectsApi.NewCustomerAsync(owner, "شركة الخليج للمقاولات");
        var project = await ProjectsApi.CreateOkAsync(owner, ProjectsApi.Body(customer, "برج السالمية", 10));
        var id = ProjectsApi.IdOf(project);

        var floor1 = await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, customer, id, 4200m, "الطابق 1"));
        var paid = await OrdersApi.PayAsync(owner, OrdersApi.IdOf(floor1), OrdersApi.Etag(floor1), 1800m, ProjectsApi.Ago(20), "transfer");
        await OrdersApi.PayAsync(owner, OrdersApi.IdOf(floor1), OrdersApi.EtagOf(paid), 1200m, ProjectsApi.Ago(6), "knet");
        await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, customer, id, 3150.5m, "الطابق 2"));
        var floor3 = await ProjectsApi.OrderAsync(owner, products, customer, id, 2900m, "الطابق 3");
        await OrdersApi.PayAsync(owner, OrdersApi.IdOf(floor3), OrdersApi.Etag(floor3), 500m, ProjectsApi.Ago(3), "cash");
        for (var i = 0; i < 9; i++)
        {
            var extra = await ProjectsApi.InvoiceAsync(owner, await ProjectsApi.OrderAsync(owner, products, customer, null, 180m + (i * 35)));
            await OrdersApi.PayAsync(owner, OrdersApi.IdOf(extra), OrdersApi.Etag(extra), 100m + (i * 10), ProjectsApi.Ago(2 + i), i % 2 == 0 ? "cash" : "knet");
        }

        var fresh = await ProjectsApi.GetAsync(owner, id);
        var handed = await ProjectsApi.PostAsync(owner, id, "handover", ProjectsApi.Etag(fresh), new { on = ProjectsApi.Ago(1) });
        var released = await ProjectsApi.PostAsync(owner, id, "release-retention", OrdersApi.EtagOf(handed), new { on = OrdersApi.Today(), early = true });
        Assert.True(released.IsSuccessStatusCode);

        await PreviewStatement.DrawAsync(owner, customer);
        var url = $"/api/v1/customers/{customer}/statement";
        await Save(folder, "statement-ar.pdf", await owner.GetAsync($"{url}.pdf?from={ProjectsApi.Ago(60)}"));
        await Save(folder, "statement-en.pdf", await owner.GetAsync($"{url}.pdf?from={ProjectsApi.Ago(60)}&lang=en"));
        await Save(folder, "statement-project-ar.pdf", await owner.GetAsync($"{url}.pdf?projectId={id}"));
        await Save(folder, "statement.xlsx", await owner.GetAsync($"{url}.xlsx?from={ProjectsApi.Ago(60)}"));
    }

    private static async Task Save(string folder, string name, HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, name);
        await File.WriteAllBytesAsync(Path.Combine(folder, name), await response.Content.ReadAsByteArrayAsync());
    }
}
