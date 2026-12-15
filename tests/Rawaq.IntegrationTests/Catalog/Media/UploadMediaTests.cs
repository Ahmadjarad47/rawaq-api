using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;
using Rawaq.Infrastructure.Files;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Files;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;
using SkiaSharp;

namespace Rawaq.IntegrationTests.Catalog.Media;

/// <summary>S28.1 to S28.6, S28.13, S28.17 and S28.22: uploading product photos and the 3D model (R1 to R7, R9, R10), plus Review Focus 2 and 5 of the plan.</summary>
[Collection(ApiCollection.Name)]
public sealed class UploadMediaTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly string[] PhotoFiles = ["1600.jpg", "1600.webp", "480.webp", "960.webp"];

    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S28_1_jpeg_with_exif_gives_four_variants_and_first_becomes_cover()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);

        var response = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(4000, 3000, orientation: 6), name: "C:\\fakepath\\IMG_0042.jpeg", altAr: " باب أبيض ");
        var first = await IdentityApi.JsonAsync(response);
        var second = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var id = MediaApi.IdOf(first);
        var keys = await MediaApi.StoredKeysAsync(factory, productId);
        var jpg = await MediaApi.StoredAsync(factory, ProductMediaKeys.For(productId, id, MediaVariant.Jpg1600));
        var webp = await MediaApi.StoredAsync(factory, ProductMediaKeys.For(productId, id, MediaVariant.W1600));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/products/{productId}/media/{id}", response.Headers.Location!.ToString());
        Assert.Equal(MediaApi.Etag(first), response.Headers.ETag!.ToString());
        Assert.Equal("photo", first.GetProperty("kind").GetString());
        Assert.True(first.GetProperty("isCover").GetBoolean());
        Assert.Equal(0, first.GetProperty("sortOrder").GetInt32());
        Assert.Equal((1200, 1600), (first.GetProperty("width").GetInt32(), first.GetProperty("height").GetInt32()));
        Assert.Equal("IMG_0042.jpg", first.GetProperty("originalName").GetString());
        Assert.Equal("باب أبيض", first.GetProperty("altAr").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("color").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("triangles").ValueKind);
        Assert.True(first.GetProperty("colorOnProduct").GetBoolean());
        Assert.False(string.IsNullOrEmpty(first.GetProperty("uploadedByName").GetString()));
        Assert.False(second.GetProperty("isCover").GetBoolean());
        Assert.Equal(1, second.GetProperty("sortOrder").GetInt32());

        Assert.Equal(PhotoFiles.Select(f => $"catalog/{productId:N}/{id:N}/{f}"), keys.Where(k => k.Contains($"{id:N}", StringComparison.Ordinal)));
        Assert.Equal(8, keys.Count);
        var described = FilesApi.Describe(jpg);
        Assert.Equal((1200, 1600, SKEncodedOrigin.TopLeft), (described.Width, described.Height, described.Origin));
        Assert.False(FilesApi.Contains(jpg, "Exif"u8));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(webp)), await factory.ScalarAsync($"SELECT hash FROM catalog.product_media WHERE id = '{id}'"));
        var total = 0L;
        foreach (var file in PhotoFiles)
        {
            total += (await MediaApi.StoredAsync(factory, $"catalog/{productId:N}/{id:N}/{file}")).Length;
        }

        Assert.Equal(total, first.GetProperty("size").GetInt64());
    }

    [Fact]
    public async Task Upload_with_is_cover_takes_the_cover_from_the_old_one()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var first = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));

        var second = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800), isCover: true);

        Assert.True(first.GetProperty("isCover").GetBoolean());
        Assert.True(second.GetProperty("isCover").GetBoolean());
        Assert.Equal(MediaApi.IdOf(second).ToString(), await factory.ScalarAsync($"SELECT id FROM catalog.product_media WHERE product_id = '{productId}' AND is_cover"));
    }

    [Fact]
    public async Task S28_2_text_as_jpg_svg_small_and_oversize_are_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var big = new byte[(15 * 1024 * 1024) + 1];
        FilesApi.Jpeg(1000, 800).CopyTo(big, 0);

        var text = await MediaApi.UploadAsync(owner, productId, "hello, not an image"u8.ToArray(), name: "x.jpg");
        var svg = await MediaApi.UploadAsync(owner, productId, "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"900\"/>"u8.ToArray(), name: "door.svg");
        var small = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(600, 400));
        var large = await MediaApi.UploadAsync(owner, productId, big);
        var empty = await MediaApi.UploadAsync(owner, productId, []);
        var glbAsPhoto = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb());

        Assert.All([text, svg, small, large, empty, glbAsPhoto], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        var problem = await IdentityApi.JsonAsync(text);
        Assert.Equal("Media.TypeNotAllowed", problem.GetProperty("code").GetString());
        Assert.Equal(["image/jpeg", "image/png", "image/webp"], problem.GetProperty("allowed").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("Media.TypeNotAllowed", await IdentityApi.CodeAsync(svg));
        var tooSmall = await IdentityApi.JsonAsync(small);
        Assert.Equal("Media.TooSmall", tooSmall.GetProperty("code").GetString());
        Assert.Equal(800, tooSmall.GetProperty("minSide").GetInt32());
        var tooLarge = await IdentityApi.JsonAsync(large);
        Assert.Equal("Media.TooLarge", tooLarge.GetProperty("code").GetString());
        Assert.Equal(15L * 1024 * 1024, tooLarge.GetProperty("maxBytes").GetInt64());
        Assert.Equal("Media.Empty", await IdentityApi.CodeAsync(empty));
        Assert.Equal("Media.TypeNotAllowed", await IdentityApi.CodeAsync(glbAsPhoto));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
        Assert.Empty(await MediaApi.StoredKeysAsync(factory, productId));
    }

    [Fact]
    public async Task S28_3_thirteenth_photo_is_409_then_accepted_after_delete()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var photo = FilesApi.Jpeg(1000, 800);
        var uploaded = new List<JsonElement>();
        for (var i = 0; i < 12; i++)
        {
            uploaded.Add(await MediaApi.UploadOkAsync(owner, productId, photo));
        }

        var refused = await MediaApi.UploadAsync(owner, productId, photo);
        var model = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(), kind: "model");
        await factory.ExecuteAsync($"UPDATE catalog.product_media SET deleted_at = now(), is_cover = false WHERE id = '{MediaApi.IdOf(uploaded[5])}'");
        var again = await MediaApi.UploadAsync(owner, productId, photo);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await IdentityApi.JsonAsync(refused);
        Assert.Equal("Media.LimitReached", problem.GetProperty("code").GetString());
        Assert.Equal(12, problem.GetProperty("limit").GetInt32());
        Assert.Equal(HttpStatusCode.Created, model.StatusCode);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal(12, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND kind = 'photo' AND deleted_at IS NULL"));
    }

    [Fact]
    public async Task Two_models_uploaded_at_the_same_moment_leave_one_model_and_the_other_gets_409_limit_1()
    {
        // Both uploads are held at their model.glb write until both got there: each read "no live model", so the one-live-model index decides (R4, M4).
        var root = Path.Combine(Path.GetTempPath(), "rawaq-model-race-" + Guid.NewGuid().ToString("N"));
        var store = new BarrierFileStore(new LocalFileStore(root), parties: 2, gated: key => key.EndsWith("/model.glb", StringComparison.Ordinal));
        try
        {
            await using var host = factory.CreateHost(configure: b => b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IFileStore>();
                services.AddSingleton<IFileStore>(store);
            }));
            using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);
            var productId = await NewProductAsync(owner);

            var responses = await Task.WhenAll(
                MediaApi.UploadAsync(owner, productId, MediaApi.Glb(), kind: "model", name: "first.glb"),
                MediaApi.UploadAsync(owner, productId, MediaApi.Glb(), kind: "model", name: "second.glb"));

            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
            var problem = await IdentityApi.JsonAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict));
            Assert.Equal("Media.LimitReached", problem.GetProperty("code").GetString());
            Assert.Equal(1, problem.GetProperty("limit").GetInt32());
            var winner = MediaApi.IdOf(await IdentityApi.JsonAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Created)));
            Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND kind = 'model' AND deleted_at IS NULL"));
            // R10: the loser's file went with its row.
            Assert.Equal(
                [ProductMediaKeys.For(productId, winner, MediaVariant.Model)],
                (await store.ListAsync($"catalog/{productId:N}/", CancellationToken.None)).Select(o => o.Key));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task S28_4_colour_not_on_product_is_422_and_on_product_is_201()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Colour Door", ["white", "black"]);
        var productId = CatalogApi.IdOf(product);

        var notOnProduct = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "walnut");
        var unknown = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "ultraviolet");
        var onModel = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(), kind: "model", color: "white");
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.UpdateProductAsync(owner, product, ("colors", new[] { "white", "black", "walnut" }))).StatusCode);
        var walnut = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "walnut");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, notOnProduct.StatusCode);
        Assert.Equal("Media.ColorNotOnProduct", await IdentityApi.CodeAsync(notOnProduct));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal("Media.ColorNotOnProduct", await IdentityApi.CodeAsync(unknown));
        Assert.Equal(HttpStatusCode.BadRequest, onModel.StatusCode);
        var invalid = await IdentityApi.JsonAsync(onModel);
        Assert.Equal("Media.Invalid", invalid.GetProperty("code").GetString());
        Assert.Equal(["color"], invalid.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("walnut", walnut.GetProperty("color").GetString());
        Assert.True(walnut.GetProperty("colorOnProduct").GetBoolean());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    [Fact]
    public async Task Photo_tagged_with_inactive_colour_still_on_product_is_201()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var made = await MasterDataApi.CreateLookupAsync(owner, "door-color", "تركواز", new { hex = "#008080" }, "Teal");
        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
        var productId = CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, "Teal Door", ["white", "teal"]));
        var deactivated = await MasterDataApi.UpdateLookupAsync(owner, await MasterDataApi.LookupAsync(owner, "door-color", "teal"), ("active", false));

        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "teal");

        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.Equal("teal", photo.GetProperty("color").GetString());
        Assert.True(photo.GetProperty("colorOnProduct").GetBoolean());
    }

    [Fact]
    public async Task S28_5_valid_glb_201_external_uri_400_text_gltf_400_unlisted_extension_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var glb = MediaApi.Glb();

        var response = await MediaApi.UploadAsync(owner, productId, glb, kind: "model", name: "door.GLB");
        var model = await IdentityApi.JsonAsync(response);
        var https = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(change: j => j["buffers"]![0]!["uri"] = "https://evil.example/door.bin"), kind: "model");
        var data = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(change: j => j["buffers"]![0]!["uri"] = "data:application/octet-stream;base64,AAAA"), kind: "model");
        var text = await MediaApi.UploadAsync(owner, productId, "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"uri\":\"door.bin\",\"byteLength\":44}]}"u8.ToArray(), kind: "model", name: "door.gltf");
        var extension = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(change: j => j["extensionsUsed"] = new JsonArray("KHR_texture_basisu")), kind: "model");
        var photoAsModel = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(1000, 800), kind: "model");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("model", model.GetProperty("kind").GetString());
        Assert.Equal(1, model.GetProperty("triangles").GetInt32());
        Assert.Equal(0, model.GetProperty("textureCount").GetInt32());
        Assert.Equal(glb.Length, model.GetProperty("size").GetInt64());
        Assert.False(model.GetProperty("isCover").GetBoolean());
        Assert.Equal(JsonValueKind.Null, model.GetProperty("width").ValueKind);
        Assert.Equal("door.glb", model.GetProperty("originalName").GetString());
        Assert.Equal(glb, await MediaApi.StoredAsync(factory, ProductMediaKeys.For(productId, MediaApi.IdOf(model), MediaVariant.Model)));
        Assert.Equal([$"catalog/{productId:N}/{MediaApi.IdOf(model):N}/model.glb"], await MediaApi.StoredKeysAsync(factory, productId));

        Assert.Equal("external-uri", await ReasonAsync(https));
        Assert.Equal("external-uri", await ReasonAsync(data));
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        var problem = await IdentityApi.JsonAsync(text);
        Assert.Equal("Media.TypeNotAllowed", problem.GetProperty("code").GetString());
        Assert.Equal(["model/gltf-binary"], problem.GetProperty("allowed").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("extension-not-allowed", await ReasonAsync(extension));
        Assert.Equal("Media.TypeNotAllowed", await IdentityApi.CodeAsync(photoAsModel));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    [Fact]
    public async Task Textures_are_probed_and_one_above_4096_or_unreadable_is_refused()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);

        var huge = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(texture: MediaApi.Png(4097, 2)), kind: "model");
        var unreadable = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(texture: "not an image at all"u8.ToArray()), kind: "model");
        var fine = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(texture: MediaApi.Png(4096, 2)), kind: "model");

        Assert.Equal("texture-too-large", await ReasonAsync(huge));
        Assert.Equal("texture-type", await ReasonAsync(unreadable));
        Assert.Equal(1, fine.GetProperty("textureCount").GetInt32());
    }

    [Fact]
    public async Task Texture_whose_bytes_are_not_its_declared_type_is_texture_type()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);

        // Both decode in Skia (Probe gives a size), but neither is the image/png the GLB declares.
        var gif = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(texture: MediaApi.Gif()), kind: "model");
        var bmp = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(texture: MediaApi.Bmp()), kind: "model");
        var jpegAsPng = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(texture: FilesApi.Jpeg(16, 16)), kind: "model");
        var jpegAsJpeg = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(texture: FilesApi.Jpeg(16, 16), textureMime: "image/jpeg"), kind: "model");

        Assert.Equal("texture-type", await ReasonAsync(gif));
        Assert.Equal("texture-type", await ReasonAsync(bmp));
        Assert.Equal("texture-type", await ReasonAsync(jpegAsPng));
        Assert.Equal(1, jpegAsJpeg.GetProperty("textureCount").GetInt32());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    [Fact]
    public async Task S28_6_second_model_soft_deletes_first_and_missing_tint_material_is_400()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));

        var first = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb("leaf"), kind: "model", tint: "leaf");
        var second = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb("frame"), kind: "model");
        var missing = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb("frame"), kind: "model", tint: "leaf");
        var tintOnPhoto = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(1000, 800), tint: "leaf");
        var coverModel = await MediaApi.UploadAsync(owner, productId, MediaApi.Glb(), kind: "model", isCover: true);

        Assert.Equal("leaf", first.GetProperty("tintMaterial").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("tintMaterial").ValueKind);
        Assert.Equal(2, second.GetProperty("sortOrder").GetInt32());
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE id = '{MediaApi.IdOf(first)}' AND deleted_at IS NOT NULL AND deleted_by IS NOT NULL"));
        Assert.Equal(MediaApi.IdOf(second).ToString(), await factory.ScalarAsync($"SELECT id FROM catalog.product_media WHERE product_id = '{productId}' AND kind = 'model' AND deleted_at IS NULL"));
        Assert.Equal("tint-material-missing", await ReasonAsync(missing));
        Assert.Equal(HttpStatusCode.BadRequest, tintOnPhoto.StatusCode);
        Assert.Equal(["tintMaterial"], (await IdentityApi.JsonAsync(tintOnPhoto)).GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(["isCover"], (await IdentityApi.JsonAsync(coverModel)).GetProperty("failedRules").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND kind = 'model' AND deleted_at IS NULL"));
    }

    [Fact]
    public async Task S28_13_without_catalog_edit_upload_is_403_and_anonymous_is_401()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        using var sales = await factory.SignedInClientAsync("noura@rawaq.example");
        using var anonymous = factory.CreateBareClient();

        var forbidden = await MediaApi.UploadAsync(sales, productId, FilesApi.Jpeg(1000, 800));
        var unauthorised = await MediaApi.UploadAsync(anonymous, productId, FilesApi.Jpeg(1000, 800));
        var kindMissing = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(1000, 800), kind: "video");

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("Auth.Forbidden", await IdentityApi.CodeAsync(forbidden));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorised.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, kindMissing.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    [Fact]
    public async Task S28_17_db_failure_after_files_leaves_no_row_and_no_files()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        await using var host = HostWithMediaSave(() => throw new InvalidOperationException("The database is down (test)."));
        using var client = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);

        var photo = await MediaApi.UploadAsync(client, productId, FilesApi.Jpeg(1000, 800));
        var model = await MediaApi.UploadAsync(client, productId, MediaApi.Glb(), kind: "model");

        Assert.Equal(HttpStatusCode.InternalServerError, photo.StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError, model.StatusCode);
        Assert.Empty(await MediaApi.StoredKeysAsync(factory, productId));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    [Fact]
    public async Task S28_22_upload_does_not_change_product_version()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var read = await owner.GetAsync($"/api/v1/products/{productId}");
        var product = await IdentityApi.JsonAsync(read);

        await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model");
        var saved = await IdentityApi.SendAsync(owner, HttpMethod.Put, $"/api/v1/products/{productId}", read.Headers.ETag!.ToString(), CatalogApi.BodyOf(product, ("price", 61m)));

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }

    [Fact]
    public async Task Upload_to_deleted_product_is_404_and_leaves_no_files()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Short Lived Door");
        var productId = CatalogApi.IdOf(product);
        Assert.Equal(HttpStatusCode.NoContent, (await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"/api/v1/products/{productId}", CatalogApi.Etag(product))).StatusCode);

        var photo = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var unknown = await MediaApi.UploadAsync(owner, Guid.NewGuid(), MediaApi.Glb(), kind: "model");

        Assert.Equal(HttpStatusCode.NotFound, photo.StatusCode);
        Assert.Equal("Product.NotFound", await IdentityApi.CodeAsync(photo));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Empty(await MediaApi.StoredKeysAsync(factory, productId));
    }

    [Fact]
    public async Task Product_deleted_while_the_files_are_written_is_404_and_leaves_no_files()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        await using var host = HostWithMediaSave(() => factory.ExecuteAsync($"DELETE FROM catalog.products WHERE id = '{productId}'"));
        using var client = await factory.SignedInClientAsync(IdentityApi.OwnerEmail, host: host);

        var photo = await MediaApi.UploadAsync(client, productId, FilesApi.Jpeg(1000, 800));

        Assert.Equal(HttpStatusCode.NotFound, photo.StatusCode);
        Assert.Equal("Product.NotFound", await IdentityApi.CodeAsync(photo));
        Assert.Empty(await MediaApi.StoredKeysAsync(factory, productId));
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}'"));
    }

    private static async Task<Guid> NewProductAsync(HttpClient owner) => CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, "Media Door"));

    private static async Task<string> ReasonAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Media.ModelInvalid", problem.GetProperty("code").GetString());
        return problem.GetProperty("reason").GetString()!;
    }

    /// <summary>An API instance whose unit of work runs <paramref name="beforeMediaSave"/> just before it saves a new media row (after the files are written, R10).</summary>
    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> HostWithMediaSave(Func<Task> beforeMediaSave) =>
        factory.CreateHost(configure: b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUnitOfWork>();
            services.AddScoped<IUnitOfWork>(sp => new MediaSaveHook(sp.GetRequiredService<ApplicationDbContext>(), beforeMediaSave));
        }));

    private sealed class MediaSaveHook(ApplicationDbContext context, Func<Task> beforeMediaSave) : IUnitOfWork
    {
        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (context.ChangeTracker.Entries<ProductMedia>().Any(e => e.State == EntityState.Added))
            {
                await beforeMediaSave();
            }

            return await context.SaveChangesAsync(cancellationToken);
        }

        public Task<TResult> InTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> work, CancellationToken cancellationToken = default)
            where TResult : Result => context.InTransactionAsync(work, cancellationToken);
    }
}
