using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Rawaq.IntegrationTests.Files;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;

namespace Rawaq.IntegrationTests.Catalog.Media;

/// <summary>S28.9 to S28.12, S28.20 and S28.21: serving the files (public hashed URLs, the dashboard, the share cover) and the media on the product responses (R12 to R14, R17).</summary>
[Collection(ApiCollection.Name)]
public sealed class ServeMediaTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Immutable = "public, max-age=31536000, immutable";

    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S28_9_public_bytes_have_immutable_cache_and_security_headers_wrong_hash_404_and_304()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var productId = await NewProductAsync(owner, "Serve Public Door");
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var src = (await PhotosAsync(owner, productId)).EnumerateArray().Single().GetProperty("src");
        var url = src.GetProperty("960").GetString()!;
        var hash8 = url.Split('/')[^2];

        var response = await anonymous.GetAsync(url);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var stored = await MediaApi.StoredAsync(factory, $"catalog/{productId:N}/{MediaApi.IdOf(photo):N}/960.webp");

        Assert.Equal($"/api/v1/public/media/{MediaApi.IdOf(photo)}/{hash8}/960.webp", url);
        Assert.Matches("^[0-9a-f]{8}$", hash8);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(stored, bytes);
        Assert.Equal(stored.Length, response.Content.Headers.ContentLength);
        Assert.Equal(Immutable, CacheControl(response));
        AssertSecurityHeaders(response);
        Assert.NotNull(response.Headers.ETag);
        Assert.False(response.Content.Headers.Contains("Content-Disposition"));

        Assert.Equal("image/jpeg", (await anonymous.GetAsync(src.GetProperty("jpg").GetString())).Content.Headers.ContentType!.MediaType);
        Assert.Equal("image/webp", (await anonymous.GetAsync(src.GetProperty("480").GetString())).Content.Headers.ContentType!.MediaType);
        Assert.Equal("image/webp", (await anonymous.GetAsync(src.GetProperty("1600").GetString())).Content.Headers.ContentType!.MediaType);
        Assert.NotEqual(response.Headers.ETag, (await anonymous.GetAsync(src.GetProperty("480").GetString())).Headers.ETag);

        var wrongHash = (hash8[0] == '0' ? "1" : "0") + hash8[1..];
        var prefix = $"/api/v1/public/media/{MediaApi.IdOf(photo)}";
        foreach (var notFound in new[]
        {
            $"{prefix}/{wrongHash}/960.webp",
            $"{prefix}/{hash8.ToUpperInvariant()}/960.webp",
            $"{prefix}/{hash8}x/960.webp",
            $"{prefix}/{hash8}/960.png",
            $"{prefix}/{hash8}/960.WEBP",
            $"{prefix}/{hash8}/model.glb",
            $"/api/v1/public/media/{Guid.NewGuid()}/{hash8}/960.webp",
        })
        {
            var missing = await anonymous.GetAsync(notFound);
            Assert.True(missing.StatusCode == HttpStatusCode.NotFound, notFound);
            Assert.Equal("Media.NotFound", await IdentityApi.CodeAsync(missing));
        }

        using var again = new HttpRequestMessage(HttpMethod.Get, url);
        again.Headers.TryAddWithoutValidation("If-None-Match", response.Headers.ETag!.ToString());
        var notModified = await anonymous.SendAsync(again);

        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
        Assert.Equal(response.Headers.ETag, notModified.Headers.ETag);
        Assert.Empty(await notModified.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task S28_10_inactive_product_public_404_admin_200_deleted_media_404_both()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var sales = await factory.SignedInClientAsync("noura@rawaq.example");
        using var anonymous = factory.CreateBareClient();
        var productId = await NewProductAsync(owner, "Serve Inactive Door");
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var publicUrl = (await PhotosAsync(owner, productId)).EnumerateArray().Single().GetProperty("src").GetProperty("960").GetString()!;
        var adminUrl = $"{MediaApi.Url(productId)}/{MediaApi.IdOf(photo)}/960.webp";

        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(publicUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SetActiveAsync(owner, productId, false)).StatusCode);

        var publicOff = await anonymous.GetAsync(publicUrl);
        var admin = await sales.GetAsync(adminUrl);
        var adminAnonymous = await anonymous.GetAsync(adminUrl);
        var otherProduct = await owner.GetAsync($"{MediaApi.Url(Guid.NewGuid())}/{MediaApi.IdOf(photo)}/960.webp");
        var wrongKind = await owner.GetAsync($"{MediaApi.Url(productId)}/{MediaApi.IdOf(photo)}/model.glb");
        var unknownVariant = await owner.GetAsync($"{MediaApi.Url(productId)}/{MediaApi.IdOf(photo)}/2000.webp");

        Assert.Equal(HttpStatusCode.NotFound, publicOff.StatusCode);
        Assert.Equal("Media.NotFound", await IdentityApi.CodeAsync(publicOff));
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal("image/webp", admin.Content.Headers.ContentType!.MediaType);
        Assert.Equal("private, max-age=3600", CacheControl(admin));
        AssertSecurityHeaders(admin);
        Assert.Equal(await MediaApi.StoredAsync(factory, $"catalog/{productId:N}/{MediaApi.IdOf(photo):N}/960.webp"), await admin.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, adminAnonymous.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherProduct.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, wrongKind.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownVariant.StatusCode);

        using var again = new HttpRequestMessage(HttpMethod.Get, adminUrl);
        again.Headers.TryAddWithoutValidation("If-None-Match", admin.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.NotModified, (await sales.SendAsync(again)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await SetActiveAsync(owner, productId, true)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await MediaApi.DeleteAsync(owner, productId, (await MediaApi.ListAsync(owner, productId))[0])).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(publicUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sales.GetAsync(adminUrl)).StatusCode);
    }

    [Fact]
    public async Task S28_11_public_detail_lists_photos_cover_first_and_hides_colours_removed_from_product()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var product = await CatalogApi.CreateProductAsync(owner, "Serve Colour Door", ["white", "black"]);
        var productId = CatalogApi.IdOf(product);
        var slug = product.GetProperty("slug").GetString()!;
        var white = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "white");
        var black = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "black");
        var plain = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var model = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model", tint: "leaf");
        Assert.Equal(HttpStatusCode.OK, (await MediaApi.PatchAsync(owner, productId, black, new { isCover = true, altEn = "Black door" })).StatusCode);

        var detail = await PublicAsync(anonymous, slug);
        var photos = detail.GetProperty("media").GetProperty("photos");
        var cover = photos[0];

        Assert.Equal([MediaApi.IdOf(black), MediaApi.IdOf(white), MediaApi.IdOf(plain)], photos.EnumerateArray().Select(MediaApi.IdOf));
        Assert.Equal("black", cover.GetProperty("color").GetString());
        Assert.Equal(JsonValueKind.Null, photos[2].GetProperty("color").ValueKind);
        Assert.Equal("باب تجريبي", cover.GetProperty("alt").GetProperty("ar").GetString());
        Assert.Equal("Black door", cover.GetProperty("alt").GetProperty("en").GetString());
        Assert.Equal("Serve Colour Door", photos[1].GetProperty("alt").GetProperty("en").GetString());
        Assert.Equal(1000, cover.GetProperty("width").GetInt32());
        Assert.Equal(800, cover.GetProperty("height").GetInt32());
        Assert.Equal(["480", "960", "1600", "jpg"], cover.GetProperty("src").EnumerateObject().Select(p => p.Name));
        Assert.EndsWith("/1600.jpg", cover.GetProperty("src").GetProperty("jpg").GetString(), StringComparison.Ordinal);
        var publicModel = detail.GetProperty("media").GetProperty("model");
        Assert.Matches($"^/api/v1/public/media/{MediaApi.IdOf(model)}/[0-9a-f]{{8}}/model\\.glb$", publicModel.GetProperty("src").GetString());
        Assert.Equal(model.GetProperty("size").GetInt64(), publicModel.GetProperty("size").GetInt64());
        Assert.Equal("leaf", publicModel.GetProperty("tintMaterial").GetString());
        Assert.Equal(MediaApi.IdOf(black), MediaApi.IdOf(detail.GetProperty("media").GetProperty("cover")));
        Assert.Equal(cover.GetRawText(), detail.GetProperty("media").GetProperty("cover").GetRawText());
        Assert.Equal(["cover", "photos", "model"], detail.GetProperty("media").EnumerateObject().Select(p => p.Name));
        var listedBefore = PublicListed(await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts), slug);
        Assert.Equal(["cover", "hasModel", "photoCount"], listedBefore.EnumerateObject().Select(p => p.Name));
        Assert.Equal(MediaApi.IdOf(black), MediaApi.IdOf(listedBefore.GetProperty("cover")));
        Assert.Equal(3, listedBefore.GetProperty("photoCount").GetInt32());

        var current = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/products/{productId}");
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.UpdateProductAsync(owner, current, ("colors", new[] { "white" }))).StatusCode);

        var after = (await PublicAsync(anonymous, slug)).GetProperty("media");
        var listed = PublicListed(await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts), slug);
        var admin = (await MediaApi.ListAsync(owner, productId)).EnumerateArray().Single(i => MediaApi.IdOf(i) == MediaApi.IdOf(black));
        var adminDetail = (await owner.GetFromJsonAsync<JsonElement>($"/api/v1/products/{productId}")).GetProperty("media");
        var adminListed = (await CatalogApi.ProductAsync(owner, slug)).GetProperty("media");

        // The public read hides the black photo (the cover among them): no cover, two photos.
        Assert.Equal(JsonValueKind.Null, after.GetProperty("cover").ValueKind);
        Assert.Equal([MediaApi.IdOf(white), MediaApi.IdOf(plain)], after.GetProperty("photos").EnumerateArray().Select(MediaApi.IdOf));
        Assert.Equal(JsonValueKind.Object, after.GetProperty("model").ValueKind);
        Assert.Equal(JsonValueKind.Null, listed.GetProperty("cover").ValueKind);
        Assert.True(listed.GetProperty("hasModel").GetBoolean());
        Assert.Equal(2, listed.GetProperty("photoCount").GetInt32());

        // The dashboard still has it, flagged.
        Assert.False(admin.GetProperty("colorOnProduct").GetBoolean());
        Assert.Equal(["cover", "photos", "model"], adminDetail.EnumerateObject().Select(p => p.Name));
        Assert.Equal(MediaApi.IdOf(black), MediaApi.IdOf(adminDetail.GetProperty("cover")));
        Assert.Equal([MediaApi.IdOf(black), MediaApi.IdOf(white), MediaApi.IdOf(plain)], adminDetail.GetProperty("photos").EnumerateArray().Select(MediaApi.IdOf));
        Assert.Equal(["cover", "hasModel", "photoCount"], adminListed.EnumerateObject().Select(p => p.Name));
        Assert.Equal(MediaApi.IdOf(black), MediaApi.IdOf(adminListed.GetProperty("cover")));
        Assert.Equal(3, adminListed.GetProperty("photoCount").GetInt32());
    }

    [Fact]
    public async Task S28_12_media_change_refreshes_public_read_and_publishes_products_event()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var viewer = await factory.SignedInClientAsync("dana@rawaq.example");
        using var anonymous = factory.CreateBareClient();
        var product = await CatalogApi.CreateProductAsync(owner, "Serve Event Door");
        var productId = CatalogApi.IdOf(product);
        var slug = product.GetProperty("slug").GetString()!;
        var first = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        await factory.DrainOutboxAsync();
        await using var stream = await SseClient.ConnectAsync(viewer);

        // Every read is cached now (public one and list, admin detail and list).
        Assert.Single((await PublicAsync(anonymous, slug)).GetProperty("media").GetProperty("photos").EnumerateArray());
        Assert.Equal(1, PublicListed(await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts), slug).GetProperty("photoCount").GetInt32());
        Assert.Single((await PhotosAsync(owner, productId)).EnumerateArray());
        Assert.Equal(1, (await CatalogApi.ProductAsync(owner, slug)).GetProperty("media").GetProperty("photoCount").GetInt32());
        await Task.Delay(300);

        var second = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        await factory.DrainOutboxAsync();

        Assert.Equal(2, (await PublicAsync(anonymous, slug)).GetProperty("media").GetProperty("photos").GetArrayLength());
        Assert.Equal(2, PublicListed(await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts), slug).GetProperty("photoCount").GetInt32());
        Assert.Equal(2, (await PhotosAsync(owner, productId)).GetArrayLength());
        Assert.Equal(2, (await CatalogApi.ProductAsync(owner, slug)).GetProperty("media").GetProperty("photoCount").GetInt32());

        var change = await stream.NextOfTypeAsync("change");
        Assert.Equal("products", change.Json.GetProperty("topic").GetString());
        Assert.Equal(productId.ToString(), change.Json.GetProperty("id").GetString());

        Assert.Equal(HttpStatusCode.OK, (await MediaApi.PatchAsync(owner, productId, second, new { isCover = true })).StatusCode);
        await factory.DrainOutboxAsync();
        Assert.Equal(MediaApi.IdOf(second), MediaApi.IdOf(PublicListed(await anonymous.GetFromJsonAsync<JsonElement>(CatalogApi.PublicProducts), slug).GetProperty("cover")));
        Assert.Equal([MediaApi.IdOf(second), MediaApi.IdOf(first)], (await PublicAsync(anonymous, slug)).GetProperty("media").GetProperty("photos").EnumerateArray().Select(MediaApi.IdOf));
        var updated = await stream.NextOfTypeAsync("change");
        Assert.Equal("products", updated.Json.GetProperty("topic").GetString());
        Assert.Equal(productId.ToString(), updated.Json.GetProperty("id").GetString());
        Assert.Equal("updated", updated.Json.GetProperty("action").GetString());
    }

    [Fact]
    public async Task S28_20_public_read_limit_gives_429()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Serve Limit Door");
        var productId = CatalogApi.IdOf(product);
        await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var url = (await PhotosAsync(owner, productId)).EnumerateArray().Single().GetProperty("src").GetProperty("480").GetString()!;
        var cover = $"{CatalogApi.PublicProducts}/{product.GetProperty("slug").GetString()}/cover.jpg";
        await using var limited = factory.CreateHost(configure: b => b.UseSetting("RateLimiting:PublicRead:PermitLimit", "3"));
        using var visitor = factory.CreateBareClient(limited);

        var codes = new List<HttpStatusCode>();
        foreach (var target in new[] { url, url, cover, cover })
        {
            codes.Add((await visitor.GetAsync(target)).StatusCode);
        }

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], codes);
    }

    [Fact]
    public async Task S28_21_share_cover_follows_current_cover_and_404_without_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var product = await CatalogApi.CreateProductAsync(owner, "Serve Cover Door");
        var productId = CatalogApi.IdOf(product);
        var cover = $"{CatalogApi.PublicProducts}/{product.GetProperty("slug").GetString()}/cover.jpg";

        var none = await anonymous.GetAsync(cover);
        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        Assert.Equal("Media.NotFound", await IdentityApi.CodeAsync(none));
        await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model");
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(cover)).StatusCode);

        var p0 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var p1 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1200, 900));
        var first = await anonymous.GetAsync(cover);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("image/jpeg", first.Content.Headers.ContentType!.MediaType);
        Assert.Equal("public, max-age=3600", CacheControl(first));
        AssertSecurityHeaders(first);
        Assert.Equal(await MediaApi.StoredAsync(factory, $"catalog/{productId:N}/{MediaApi.IdOf(p0):N}/1600.jpg"), await first.Content.ReadAsByteArrayAsync());

        using (var again = new HttpRequestMessage(HttpMethod.Get, cover))
        {
            again.Headers.TryAddWithoutValidation("If-None-Match", first.Headers.ETag!.ToString());
            Assert.Equal(HttpStatusCode.NotModified, (await anonymous.SendAsync(again)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await MediaApi.PatchAsync(owner, productId, p1, new { isCover = true })).StatusCode);
        var moved = await anonymous.GetAsync(cover);

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.NotEqual(first.Headers.ETag, moved.Headers.ETag);
        Assert.Equal(await MediaApi.StoredAsync(factory, $"catalog/{productId:N}/{MediaApi.IdOf(p1):N}/1600.jpg"), await moved.Content.ReadAsByteArrayAsync());

        using (var stale = new HttpRequestMessage(HttpMethod.Get, cover))
        {
            stale.Headers.TryAddWithoutValidation("If-None-Match", first.Headers.ETag!.ToString());
            Assert.Equal(HttpStatusCode.OK, (await anonymous.SendAsync(stale)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await SetActiveAsync(owner, productId, false)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(cover)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{CatalogApi.PublicProducts}/no-such-door/cover.jpg")).StatusCode);
    }

    [Fact]
    public async Task Model_is_served_as_gltf_binary_inline()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        using var anonymous = factory.CreateBareClient();
        var product = await CatalogApi.CreateProductAsync(owner, "Serve Model Door");
        var productId = CatalogApi.IdOf(product);
        var glb = MediaApi.Glb();
        var model = await MediaApi.UploadOkAsync(owner, productId, glb, kind: "model");
        var src = (await PublicAsync(anonymous, product.GetProperty("slug").GetString()!)).GetProperty("media").GetProperty("model").GetProperty("src").GetString()!;

        var response = await anonymous.GetAsync(src);
        var admin = await owner.GetAsync($"{MediaApi.Url(productId)}/{MediaApi.IdOf(model)}/model.glb");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("model/gltf-binary", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("inline; filename=\"model.glb\"", response.Content.Headers.GetValues("Content-Disposition").Single());
        Assert.Equal(Immutable, CacheControl(response));
        AssertSecurityHeaders(response);
        Assert.Equal(glb, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(glb.Length, response.Content.Headers.ContentLength);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal("model/gltf-binary", admin.Content.Headers.ContentType!.MediaType);
        Assert.Equal("inline; filename=\"model.glb\"", admin.Content.Headers.GetValues("Content-Disposition").Single());
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(src.Replace("/model.glb", "/960.webp", StringComparison.Ordinal))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{MediaApi.Url(productId)}/{MediaApi.IdOf(model)}/1600.jpg")).StatusCode);
    }

    [Fact]
    public async Task Admin_list_items_carry_media_summary_with_public_urls()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Serve Summary Door");
        var productId = CatalogApi.IdOf(product);
        var slug = product.GetProperty("slug").GetString()!;
        var cover = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model");

        var list = (await CatalogApi.ProductsAsync(owner)).GetProperty("items");
        var media = list.EnumerateArray().Single(p => p.GetProperty("slug").GetString() == slug).GetProperty("media");
        var others = list.EnumerateArray().Where(p => p.GetProperty("slug").GetString() != slug).Select(p => p.GetProperty("media")).ToList();

        Assert.Equal(MediaApi.IdOf(cover), MediaApi.IdOf(media.GetProperty("cover")));
        Assert.Matches($"^/api/v1/public/media/{MediaApi.IdOf(cover)}/[0-9a-f]{{8}}/960\\.webp$", media.GetProperty("cover").GetProperty("src").GetProperty("960").GetString());
        Assert.True(media.GetProperty("hasModel").GetBoolean());
        Assert.Equal(2, media.GetProperty("photoCount").GetInt32());
        var detail = (await owner.GetFromJsonAsync<JsonElement>($"/api/v1/products/{productId}")).GetProperty("media");
        Assert.Equal(media.GetProperty("cover").GetRawText(), detail.GetProperty("cover").GetRawText());
        Assert.Equal(2, detail.GetProperty("photos").GetArrayLength());
        Assert.NotEmpty(others);
        Assert.All(others, m =>
        {
            Assert.Equal(JsonValueKind.Null, m.GetProperty("cover").ValueKind);
            Assert.False(m.GetProperty("hasModel").GetBoolean());
            Assert.Equal(0, m.GetProperty("photoCount").GetInt32());
        });

        // One media query for the whole page, however many products it has (no query per row): the free-text search is never cached.
        await CatalogApi.ProductsAsync(owner, "q=serve");
        var before = factory.Sql.Count;
        await CatalogApi.ProductsAsync(owner, "q=serve");
        var one = factory.Sql.Count - before;
        before = factory.Sql.Count;
        Assert.True((await CatalogApi.ProductsAsync(owner, "q=door")).GetProperty("total").GetInt32() > 5);
        Assert.Equal(one, factory.Sql.Count - before);
    }

    private static async Task<Guid> NewProductAsync(HttpClient owner, string name) => CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, name));

    /// <summary><c>GET /products/{id}</c>: <c>media.photos</c> (all live photos, public URLs).</summary>
    private static async Task<JsonElement> PhotosAsync(HttpClient client, Guid productId) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/v1/products/{productId}")).GetProperty("media").GetProperty("photos");

    private static async Task<JsonElement> PublicAsync(HttpClient anonymous, string slug)
    {
        var response = await anonymous.GetAsync($"{CatalogApi.PublicProducts}/{slug}");
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static JsonElement PublicListed(JsonElement list, string slug) =>
        list.EnumerateArray().Single(p => p.GetProperty("slug").GetString() == slug).GetProperty("media");

    private static async Task<HttpResponseMessage> SetActiveAsync(HttpClient owner, Guid productId, bool active)
    {
        var current = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/products/{productId}");
        return await CatalogApi.UpdateProductAsync(owner, current, ("active", active));
    }

    /// <summary>The Cache-Control header exactly as the server wrote it (the parsed value reorders the directives).</summary>
    private static string CacheControl(HttpResponseMessage response) => response.Headers.NonValidated["Cache-Control"].ToString();

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("default-src 'none'; sandbox", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("same-origin", response.Headers.GetValues("Cross-Origin-Resource-Policy").Single());
    }
}
