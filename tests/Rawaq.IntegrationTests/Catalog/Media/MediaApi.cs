using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Domain.UnitTests.Catalog;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using SkiaSharp;

namespace Rawaq.IntegrationTests.Catalog.Media;

/// <summary>HTTP, file and GLB helpers so the part 28 scenarios read like the spec.</summary>
public static class MediaApi
{
    public static string Url(Guid productId) => $"/api/v1/products/{productId}/media";

    /// <summary><c>POST /products/{id}/media</c> as the dashboard sends it (multipart); a null field is left out of the form.</summary>
    public static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client, Guid productId, byte[] content, string kind = "photo", string? color = null, string? tint = null, bool? isCover = null,
        string? name = null, string? altAr = null, string? altEn = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(kind), "kind");
        Add(form, "color", color);
        Add(form, "tintMaterial", tint);
        Add(form, "isCover", isCover?.ToString(CultureInfo.InvariantCulture).ToLowerInvariant());
        Add(form, "altAr", altAr);
        Add(form, "altEn", altEn);

        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(kind == "model" ? "model/gltf-binary" : "image/jpeg");
        form.Add(file, "file", name ?? (kind == "model" ? "door.glb" : "door.jpg"));
        return await client.PostAsync(Url(productId), form);
    }

    public static async Task<JsonElement> UploadOkAsync(
        HttpClient client, Guid productId, byte[] content, string kind = "photo", string? color = null, string? tint = null, bool? isCover = null, string? name = null)
    {
        var response = await UploadAsync(client, productId, content, kind, color, tint, isCover, name);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary><c>GET /products/{id}/media</c>: the live items.</summary>
    public static async Task<JsonElement> ListAsync(HttpClient client, Guid productId)
    {
        var response = await client.GetAsync(Url(productId));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items");
    }

    /// <summary><c>PATCH /products/{id}/media/{mediaId}</c> with the media's ETag.</summary>
    public static Task<HttpResponseMessage> PatchAsync(HttpClient client, Guid productId, JsonElement media, object body) =>
        IdentityApi.SendAsync(client, HttpMethod.Patch, $"{Url(productId)}/{IdOf(media)}", Etag(media), body);

    /// <summary><c>PUT /products/{id}/media/order</c> (no If-Match, R8).</summary>
    public static Task<HttpResponseMessage> ReorderAsync(HttpClient client, Guid productId, IEnumerable<Guid> ids) =>
        IdentityApi.SendAsync(client, HttpMethod.Put, $"{Url(productId)}/order", null, new { ids = ids.ToArray() });

    /// <summary><c>DELETE /products/{id}/media/{mediaId}</c> with the media's ETag.</summary>
    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, Guid productId, JsonElement media) =>
        IdentityApi.SendAsync(client, HttpMethod.Delete, $"{Url(productId)}/{IdOf(media)}", Etag(media));

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    /// <summary>The keys in the store under <c>catalog/{productId:N}/</c>.</summary>
    public static async Task<IReadOnlyList<string>> StoredKeysAsync(ApiFactory factory, Guid productId) =>
        [.. (await factory.Services.GetRequiredService<IFileStore>().ListAsync($"catalog/{productId:N}/", CancellationToken.None)).Select(o => o.Key).Order(StringComparer.Ordinal)];

    public static async Task<byte[]> StoredAsync(ApiFactory factory, string key)
    {
        await using var stream = await factory.Services.GetRequiredService<IFileStore>().OpenReadAsync(key, CancellationToken.None);
        Assert.NotNull(stream);
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }

    /// <summary>
    /// A valid GLB (one triangle, one material named <paramref name="material"/>), with one embedded texture when <paramref name="texture"/> is given, after <paramref name="change"/>
    /// edits its glTF JSON.
    /// </summary>
    public static byte[] Glb(string material = "leaf", byte[]? texture = null, string textureMime = "image/png", Action<JsonObject>? change = null)
    {
        var json = GlbBuilder.Triangle(material);
        var bin = GlbBuilder.TriangleBin();
        if (texture is not null)
        {
            json["bufferViews"]!.AsArray().Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = 44, ["byteLength"] = texture.Length });
            json["images"] = new JsonArray(new JsonObject { ["bufferView"] = 2, ["mimeType"] = textureMime });
            json["buffers"]![0]!["byteLength"] = 44 + texture.Length;
            bin = [.. bin, 0, 0, .. texture];
        }

        change?.Invoke(json);
        return GlbBuilder.Build(json, bin);
    }

    /// <summary>A PNG of the size asked for (one colour), to embed as a texture.</summary>
    public static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.SaddleBrown);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>A 1 x 1 GIF89a (SkiaSharp decodes GIF but cannot write it).</summary>
    public static byte[] Gif() =>
    [
        .. "GIF89a"u8, 0x01, 0x00, 0x01, 0x00, 0x80, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0x00,
        0x2C, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x02, 0x44, 0x01, 0x00, 0x3B,
    ];

    /// <summary>A 1 x 1 24-bit BMP (one white pixel, the row padded to 4 bytes).</summary>
    public static byte[] Bmp() =>
    [
        .. "BM"u8, 58, 0, 0, 0, 0, 0, 0, 0, 54, 0, 0, 0,
        40, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 24, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0x13, 0x0B, 0, 0, 0x13, 0x0B, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0xFF, 0xFF, 0xFF, 0x00,
    ];

    private static void Add(MultipartFormDataContent form, string name, string? value)
    {
        if (value is not null)
        {
            form.Add(new StringContent(value), name);
        }
    }
}
