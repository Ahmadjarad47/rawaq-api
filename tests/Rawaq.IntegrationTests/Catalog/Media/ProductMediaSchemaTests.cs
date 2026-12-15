using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;

namespace Rawaq.IntegrationTests.Catalog.Media;

/// <summary>Part 28 storage (section 2.1, R15, S28.15): the one live cover and the one live model per product, the cascade from the product, and the door colour usage.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProductMediaSchemaTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Second_live_cover_on_same_product_violates_unique_index()
    {
        var productId = await SeededProductIdAsync();
        await SaveAsync(Photo(productId, cover: true, sortOrder: 0));

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(Photo(productId, cover: true, sortOrder: 1)));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND is_cover"));
    }

    [Fact]
    public async Task Second_live_model_violates_unique_index()
    {
        var productId = await SeededProductIdAsync();
        await SaveAsync(Model(productId, sortOrder: 0));

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(Model(productId, sortOrder: 1)));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND kind = 'model'"));
    }

    [Fact]
    public async Task Soft_deleted_cover_does_not_count()
    {
        var productId = await SeededProductIdAsync();
        var oldCover = Photo(productId, cover: true, sortOrder: 0);
        var oldModel = Model(productId, sortOrder: 1);
        oldCover.Delete(DateTimeOffset.UtcNow, null);
        oldModel.Delete(DateTimeOffset.UtcNow, null);
        await SaveAsync(oldCover, oldModel);

        await SaveAsync(Photo(productId, cover: true, sortOrder: 2), Model(productId, sortOrder: 3));

        Assert.Equal(2, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND deleted_at IS NULL"));
        Assert.Equal(4, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    [Fact]
    public async Task Deleting_product_cascades_media_rows()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Media Cascade Door");
        var productId = CatalogApi.IdOf(product);
        await SaveAsync(Photo(productId, cover: true, sortOrder: 0, color: "white"), Model(productId, sortOrder: 1));

        var delete = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/products/{productId}", CatalogApi.Etag(product));

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    [Fact]
    public async Task S28_15_deleting_a_door_color_used_by_a_live_photo_is_409_with_usage()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var made = await MasterDataApi.CreateLookupAsync(owner, "door-color", "تركواز", new { hex = "#008080" }, "Teal");
        var teal = await made.Content.ReadFromJsonAsync<JsonElement>();
        var productId = await SeededProductIdAsync();
        var gone = Photo(productId, cover: false, sortOrder: 0, color: "teal");
        gone.Delete(DateTimeOffset.UtcNow, null);
        await SaveAsync(gone, Photo(productId, cover: false, sortOrder: 1, color: "teal"));

        var delete = await MasterDataApi.DeleteLookupAsync(owner, teal);
        var problem = await IdentityApi.JsonAsync(delete);
        var usageScreen = await owner.GetFromJsonAsync<JsonElement>("/api/v1/lookups/usage?kind=door-color");

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("Lookup.InUse", problem.GetProperty("code").GetString());
        var usage = Assert.Single(problem.GetProperty("usage").EnumerateArray());
        Assert.Equal("product-media", usage.GetProperty("source").GetString());
        Assert.Equal(1, usage.GetProperty("n").GetInt32());
        Assert.Contains("product-media", usageScreen.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_door_color_used_only_by_a_soft_deleted_photo_is_deleted()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var made = await MasterDataApi.CreateLookupAsync(owner, "door-color", "تركواز", new { hex = "#008080" }, "Teal");
        var teal = await made.Content.ReadFromJsonAsync<JsonElement>();
        var gone = Photo(await SeededProductIdAsync(), cover: false, sortOrder: 0, color: "teal");
        gone.Delete(DateTimeOffset.UtcNow, null);
        await SaveAsync(gone);

        var delete = await MasterDataApi.DeleteLookupAsync(owner, teal);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(0, await factory.CountAsync("SELECT count(*) FROM masterdata.lookups WHERE kind = 'door-color' AND code = 'teal'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE id = '{gone.Id}' AND color IS NULL"));
    }

    private async Task<Guid> SeededProductIdAsync() =>
        Guid.Parse(await factory.ScalarAsync("SELECT id FROM catalog.products WHERE slug = 'pvc-plain-door'"));

    private static ProductMedia Photo(Guid productId, bool cover, short sortOrder, string? color = null) =>
        ProductMedia.Create(new ProductMediaDraft(
            Guid.CreateVersion7(), productId, MediaKind.Photo, color, cover, sortOrder, null, null, null,
            new string('a', 64), "door.jpg", 1000, 1600, 1200, null, null)).Value;

    private static ProductMedia Model(Guid productId, short sortOrder) =>
        ProductMedia.Create(new ProductMediaDraft(
            Guid.CreateVersion7(), productId, MediaKind.Model, null, false, sortOrder, null, null, "Door",
            new string('b', 64), "door.glb", 5000, null, null, 1200, 1)).Value;

    private async Task SaveAsync(params ProductMedia[] media)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Set<ProductMedia>().AddRange(media);
        await db.SaveChangesAsync();
    }
}
