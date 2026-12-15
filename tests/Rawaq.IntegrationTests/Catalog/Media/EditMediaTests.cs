using System.Net;
using System.Text.Json;
using Rawaq.IntegrationTests.Files;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.MasterData;

namespace Rawaq.IntegrationTests.Catalog.Media;

/// <summary>S28.7, S28.8, S28.13 and S28.14: editing, ordering and deleting product media (R6 to R8, R11), plus Review Focus 3 of the plan (two covers at once).</summary>
[Collection(ApiCollection.Name)]
public sealed class EditMediaTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly HttpStatusCode[] SetCoverOutcomes = [HttpStatusCode.OK, HttpStatusCode.Conflict];

    public Task InitializeAsync() => factory.ResetMasterDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task S28_7_set_cover_moves_star_and_delete_cover_promotes_first()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var model = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model");
        var p0 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var p1 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var p2 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var productEtag = await IdentityApi.EtagAsync(owner, $"/api/v1/products/{productId}");

        var moved = await MediaApi.PatchAsync(owner, productId, p1, new { isCover = true });
        var movedBody = await IdentityApi.JsonAsync(moved);
        var coverAfterMove = await CoverAsync(productId);

        // Back to the older photo: its id sorts first, so the old cover must still be released before it takes the star.
        var back = await MediaApi.PatchAsync(owner, productId, await ItemAsync(owner, productId, p0), new { isCover = true });
        var coverAfterBack = await CoverAsync(productId);

        var order = await MediaApi.ReorderAsync(owner, productId, [MediaApi.IdOf(model), MediaApi.IdOf(p0), MediaApi.IdOf(p2), MediaApi.IdOf(p1)]);
        var deleted = await MediaApi.DeleteAsync(owner, productId, await ItemAsync(owner, productId, p0));
        var items = await MediaApi.ListAsync(owner, productId);

        Assert.True(moved.StatusCode == HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        Assert.True(movedBody.GetProperty("isCover").GetBoolean());
        Assert.Equal(MediaApi.Etag(movedBody), moved.Headers.ETag!.ToString());
        Assert.NotEqual(MediaApi.Etag(p1), MediaApi.Etag(movedBody));
        Assert.Equal(MediaApi.IdOf(p1).ToString(), coverAfterMove);
        Assert.Equal(HttpStatusCode.OK, back.StatusCode);
        Assert.Equal(MediaApi.IdOf(p0).ToString(), coverAfterBack);
        Assert.Equal(HttpStatusCode.OK, order.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        // The lowest sort order of the live photos (p2 at 2) takes the cover; the model before it is no photo.
        Assert.Equal([MediaApi.IdOf(p2), MediaApi.IdOf(model), MediaApi.IdOf(p1)], items.EnumerateArray().Select(MediaApi.IdOf));
        Assert.Equal([true, false, false], items.EnumerateArray().Select(i => i.GetProperty("isCover").GetBoolean()));
        Assert.Equal(MediaApi.IdOf(p2).ToString(), await CoverAsync(productId));
        Assert.Equal("true|false", await factory.ScalarAsync($"SELECT (deleted_at IS NOT NULL)::text || '|' || is_cover::text FROM catalog.product_media WHERE id = '{MediaApi.IdOf(p0)}'"));
        Assert.Equal(productEtag, await IdentityApi.EtagAsync(owner, $"/api/v1/products/{productId}"));
    }

    [Fact]
    public async Task Deleting_the_only_photo_leaves_no_cover_and_a_model_never_becomes_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model");
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));

        var deleted = await MediaApi.DeleteAsync(owner, productId, photo);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND is_cover"));
        Assert.Single((await MediaApi.ListAsync(owner, productId)).EnumerateArray());
    }

    [Fact]
    public async Task S28_8_order_missing_extra_or_duplicate_id_is_400_and_full_set_is_200()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var otherProductId = await NewProductAsync(owner, "Other Media Door");
        var p0 = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800)));
        var p1 = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800)));
        var gone = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var model = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model"));
        var foreign = MediaApi.IdOf(await MediaApi.UploadOkAsync(owner, otherProductId, FilesApi.Jpeg(1000, 800)));
        Assert.Equal(HttpStatusCode.NoContent, (await MediaApi.DeleteAsync(owner, productId, gone)).StatusCode);
        var productEtag = await IdentityApi.EtagAsync(owner, $"/api/v1/products/{productId}");

        var refused = new[]
        {
            await MediaApi.ReorderAsync(owner, productId, [p0, p1]),
            await MediaApi.ReorderAsync(owner, productId, [p0, p1, model, Guid.NewGuid()]),
            await MediaApi.ReorderAsync(owner, productId, [p0, p1, model, MediaApi.IdOf(gone)]),
            await MediaApi.ReorderAsync(owner, productId, [p0, p1, model, foreign]),
            await MediaApi.ReorderAsync(owner, productId, [p0, p0, model]),
            await MediaApi.ReorderAsync(owner, productId, []),
            await IdentityApi.SendAsync(owner, HttpMethod.Put, $"{MediaApi.Url(productId)}/order", null, new { }),
        };
        var ok = await MediaApi.ReorderAsync(owner, productId, [model, p1, p0]);
        var body = await IdentityApi.JsonAsync(ok);
        var unknownProduct = await MediaApi.ReorderAsync(owner, Guid.NewGuid(), [p0]);

        foreach (var response in refused)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Media.OrderMismatch", await IdentityApi.CodeAsync(response));
        }

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal([p0, model, p1], items.Select(MediaApi.IdOf));
        Assert.Equal([2, 0, 1], items.Select(i => i.GetProperty("sortOrder").GetInt32()));
        Assert.Equal(body.GetProperty("items").ToString(), (await MediaApi.ListAsync(owner, productId)).ToString());
        Assert.Equal(HttpStatusCode.NotFound, unknownProduct.StatusCode);
        Assert.Equal("Product.NotFound", await IdentityApi.CodeAsync(unknownProduct));

        // Section 2.1 and decision 11: a media change never changes the product's version (R8 has no If-Match).
        Assert.Equal(productEtag, await IdentityApi.EtagAsync(owner, $"/api/v1/products/{productId}"));
    }

    [Fact]
    public async Task S28_14_patch_without_if_match_is_428_and_stale_is_412()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var url = $"{MediaApi.Url(productId)}/{MediaApi.IdOf(photo)}";

        var noIfMatch = await IdentityApi.SendAsync(owner, HttpMethod.Patch, url, null, new { altAr = "باب" });
        var deleteNoIfMatch = await IdentityApi.SendAsync(owner, HttpMethod.Delete, url, null);
        var first = await MediaApi.PatchAsync(owner, productId, photo, new { altAr = "باب" });
        var stale = await MediaApi.PatchAsync(owner, productId, photo, new { altEn = "Door" });
        var staleDelete = await MediaApi.DeleteAsync(owner, productId, photo);

        Assert.Equal(HttpStatusCode.PreconditionRequired, noIfMatch.StatusCode);
        Assert.Equal("Concurrency.PreconditionRequired", await IdentityApi.CodeAsync(noIfMatch));
        Assert.Equal(HttpStatusCode.PreconditionRequired, deleteNoIfMatch.StatusCode);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Concurrency.Stale", await IdentityApi.CodeAsync(stale));
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleDelete.StatusCode);
        Assert.Equal("باب|", await factory.ScalarAsync($"SELECT coalesce(alt_ar, '') || '|' || coalesce(alt_en, '') FROM catalog.product_media WHERE id = '{MediaApi.IdOf(photo)}'"));
        Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND deleted_at IS NULL"));
    }

    [Fact]
    public async Task S28_13_without_catalog_edit_patch_reorder_delete_are_403_and_list_is_200()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        using var sales = await factory.SignedInClientAsync("noura@rawaq.example");
        using var anonymous = factory.CreateBareClient();

        var patch = await MediaApi.PatchAsync(sales, productId, photo, new { altAr = "باب" });
        var reorder = await MediaApi.ReorderAsync(sales, productId, [MediaApi.IdOf(photo)]);
        var delete = await MediaApi.DeleteAsync(sales, productId, photo);
        var list = await sales.GetAsync(MediaApi.Url(productId));
        var anonymousList = await anonymous.GetAsync(MediaApi.Url(productId));
        var anonymousPatch = await MediaApi.PatchAsync(anonymous, productId, photo, new { altAr = "باب" });

        Assert.All([patch, reorder, delete], r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal("Auth.Forbidden", await IdentityApi.CodeAsync(patch));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var items = (await IdentityApi.JsonAsync(list)).GetProperty("items");
        Assert.Equal(MediaApi.Etag(photo), MediaApi.Etag(items[0]));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousPatch.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(MediaApi.Url(Guid.NewGuid()))).StatusCode);
    }

    [Fact]
    public async Task Patch_colour_to_one_not_on_product_is_422()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var product = await CatalogApi.CreateProductAsync(owner, "Colour Edit Door", ["white", "black"]);
        var productId = CatalogApi.IdOf(product);
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "white");
        var model = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb(), kind: "model");

        var walnut = await MediaApi.PatchAsync(owner, productId, photo, new { color = "walnut" });
        var black = await MediaApi.PatchAsync(owner, productId, photo, new { color = "black" });
        var blackBody = await IdentityApi.JsonAsync(black);
        var modelColour = await MediaApi.PatchAsync(owner, productId, model, new { color = "white" });
        var modelCover = await MediaApi.PatchAsync(owner, productId, model, new { isCover = true });

        // A colour taken off the product since does not block other edits of the photo (R6 checks a colour that changes; R14 flags the rest).
        Assert.Equal(HttpStatusCode.OK, (await CatalogApi.UpdateProductAsync(owner, product, ("colors", new[] { "white" }))).StatusCode);
        var altOnly = await MediaApi.PatchAsync(owner, productId, blackBody, new { altEn = "Black door" });
        var altOnlyBody = await IdentityApi.JsonAsync(altOnly);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, walnut.StatusCode);
        Assert.Equal("Media.ColorNotOnProduct", await IdentityApi.CodeAsync(walnut));
        Assert.Equal(HttpStatusCode.OK, black.StatusCode);
        Assert.Equal("black", blackBody.GetProperty("color").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, modelColour.StatusCode);
        Assert.Equal(["color"], await FailedRulesAsync(modelColour));
        Assert.Equal(HttpStatusCode.BadRequest, modelCover.StatusCode);
        Assert.Equal(["isCover"], await FailedRulesAsync(modelCover));
        Assert.Equal(HttpStatusCode.OK, altOnly.StatusCode);
        Assert.Equal("black", altOnlyBody.GetProperty("color").GetString());
        Assert.False(altOnlyBody.GetProperty("colorOnProduct").GetBoolean());
    }

    [Fact]
    public async Task Patch_absent_field_keeps_value_and_null_clears_it()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, "Partial Edit Door", ["white"]));
        var created = await MediaApi.UploadAsync(owner, productId, FilesApi.Jpeg(1000, 800), color: "white", altAr: "باب أبيض", altEn: "White door");
        var photo = await IdentityApi.JsonAsync(created);

        var altOnly = await IdentityApi.JsonAsync(await MediaApi.PatchAsync(owner, productId, photo, new { altEn = " Plain white door " }));
        var cleared = await MediaApi.PatchAsync(owner, productId, altOnly, new { color = (string?)null, altAr = (string?)null });
        var clearedBody = await IdentityApi.JsonAsync(cleared);
        var nothing = await MediaApi.PatchAsync(owner, productId, clearedBody, new { });
        var nothingBody = await IdentityApi.JsonAsync(nothing);

        Assert.Equal("white", altOnly.GetProperty("color").GetString());
        Assert.Equal("باب أبيض", altOnly.GetProperty("altAr").GetString());
        Assert.Equal("Plain white door", altOnly.GetProperty("altEn").GetString());
        Assert.True(altOnly.GetProperty("isCover").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Equal(JsonValueKind.Null, clearedBody.GetProperty("color").ValueKind);
        Assert.Equal(JsonValueKind.Null, clearedBody.GetProperty("altAr").ValueKind);
        Assert.Equal("Plain white door", clearedBody.GetProperty("altEn").GetString());
        Assert.True(clearedBody.GetProperty("isCover").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, nothing.StatusCode);
        Assert.Equal(MediaApi.Etag(clearedBody), MediaApi.Etag(nothingBody));
    }

    [Fact]
    public async Task Patch_tint_material_must_name_a_material_of_the_model()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var model = await MediaApi.UploadOkAsync(owner, productId, MediaApi.Glb("leaf"), kind: "model", tint: "leaf");

        var missing = await MediaApi.PatchAsync(owner, productId, model, new { tintMaterial = "frame" });
        var tooLong = await MediaApi.PatchAsync(owner, productId, model, new { tintMaterial = new string('x', 65) });
        var onPhoto = await MediaApi.PatchAsync(owner, productId, photo, new { tintMaterial = "leaf" });
        var cleared = await IdentityApi.JsonAsync(await MediaApi.PatchAsync(owner, productId, model, new { tintMaterial = (string?)null }));
        var set = await MediaApi.PatchAsync(owner, productId, cleared, new { tintMaterial = "leaf" });

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var problem = await IdentityApi.JsonAsync(missing);
        Assert.Equal("Media.ModelInvalid", problem.GetProperty("code").GetString());
        Assert.Equal("tint-material-missing", problem.GetProperty("reason").GetString());
        Assert.Equal(["tintMaterial"], await FailedRulesAsync(tooLong));
        Assert.Equal(["tintMaterial"], await FailedRulesAsync(onPhoto));
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("tintMaterial").ValueKind);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        Assert.Equal("leaf", (await IdentityApi.JsonAsync(set)).GetProperty("tintMaterial").GetString());
    }

    [Fact]
    public async Task Unknown_deleted_or_other_products_media_is_404()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var otherProductId = await NewProductAsync(owner, "Other Media Door");
        var photo = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var deleted = await MediaApi.DeleteAsync(owner, productId, photo);

        var again = await MediaApi.DeleteAsync(owner, productId, photo);
        var patchDeleted = await MediaApi.PatchAsync(owner, productId, photo, new { altAr = "باب" });
        var other = await MediaApi.UploadOkAsync(owner, otherProductId, FilesApi.Jpeg(1000, 800));
        var wrongProduct = await MediaApi.PatchAsync(owner, productId, other, new { altAr = "باب" });
        var unknown = await IdentityApi.SendAsync(owner, HttpMethod.Delete, $"{MediaApi.Url(productId)}/{Guid.NewGuid()}", "\"1\"");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.All([again, patchDeleted, wrongProduct, unknown], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal("Media.NotFound", await IdentityApi.CodeAsync(patchDeleted));
        Assert.Equal("Media.NotFound", await IdentityApi.CodeAsync(wrongProduct));
        Assert.Empty((await MediaApi.ListAsync(owner, productId)).EnumerateArray());
    }

    [Fact]
    public async Task Parallel_set_cover_never_leaves_two_covers()
    {
        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var productId = await NewProductAsync(owner);
        var p0 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var p1 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));
        var p2 = await MediaApi.UploadOkAsync(owner, productId, FilesApi.Jpeg(1000, 800));

        for (var round = 0; round < 6; round++)
        {
            // Then p1 and p2 both ask for the cover at once. Even rounds start from p0 as the cover (the old cover's row decides, R7);
            // odd rounds start with no cover at all (the one-live-cover index decides, 23505).
            var reset = await MediaApi.PatchAsync(owner, productId, await ItemAsync(owner, productId, p0), new { isCover = true });
            Assert.True(reset.IsSuccessStatusCode, await reset.Content.ReadAsStringAsync());
            if (round % 2 == 1)
            {
                Assert.Equal(HttpStatusCode.OK, (await MediaApi.PatchAsync(owner, productId, await IdentityApi.JsonAsync(reset), new { isCover = false })).StatusCode);
            }

            Assert.Equal(round % 2 == 0 ? MediaApi.IdOf(p0).ToString() : string.Empty, await CoverAsync(productId));
            var first = await ItemAsync(owner, productId, p1);
            var second = await ItemAsync(owner, productId, p2);

            var responses = await Task.WhenAll(
                MediaApi.PatchAsync(owner, productId, first, new { isCover = true }),
                MediaApi.PatchAsync(owner, productId, second, new { isCover = true }));

            foreach (var response in responses)
            {
                Assert.True(SetCoverOutcomes.Contains(response.StatusCode), $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
                if (response.StatusCode == HttpStatusCode.Conflict)
                {
                    Assert.Equal("Media.CoverConflict", await IdentityApi.CodeAsync(response));
                }
            }

            Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Equal(1, await factory.CountAsync($"SELECT count(*) FROM catalog.product_media WHERE product_id = '{productId}' AND is_cover AND deleted_at IS NULL"));
            Assert.NotEqual(MediaApi.IdOf(p0).ToString(), await CoverAsync(productId));
        }
    }

    private static async Task<Guid> NewProductAsync(HttpClient owner, string name = "Media Edit Door") => CatalogApi.IdOf(await CatalogApi.CreateProductAsync(owner, name));

    /// <summary>The current state (version included) of an uploaded item.</summary>
    private static async Task<JsonElement> ItemAsync(HttpClient client, Guid productId, JsonElement uploaded) =>
        (await MediaApi.ListAsync(client, productId)).EnumerateArray().Single(i => MediaApi.IdOf(i) == MediaApi.IdOf(uploaded));

    private static async Task<IReadOnlyList<string?>> FailedRulesAsync(HttpResponseMessage response)
    {
        var problem = await IdentityApi.JsonAsync(response);
        Assert.Equal("Media.Invalid", problem.GetProperty("code").GetString());
        return [.. problem.GetProperty("failedRules").EnumerateArray().Select(e => e.GetString())];
    }

    private Task<string> CoverAsync(Guid productId) =>
        factory.ScalarAsync($"SELECT coalesce(string_agg(id::text, ','), '') FROM catalog.product_media WHERE product_id = '{productId}' AND is_cover AND deleted_at IS NULL");
}
