using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Sales;
using SkiaSharp;

namespace Rawaq.IntegrationTests.Files;

/// <summary>HTTP, image and database helpers so the part 15 scenarios read like the spec.</summary>
public static class FilesApi
{
    public const string Files = "/api/v1/files";

    /// <summary>No attachments, the file settings back to the defaults (no signature required, five public photos) and their caches dropped.</summary>
    public static async Task ResetAsync(ApiFactory factory)
    {
        await factory.ExecuteAsync("TRUNCATE files.attachments; UPDATE masterdata.settings SET require_delivery_signature = false, require_installation_signature = false, public_photo_limit = 5;");
        await factory.Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["settings", "master-data"]);
    }

    public static Task SetAsync(ApiFactory factory, string assignments) => factory.ExecuteAsync($"UPDATE masterdata.settings SET {assignments};");

    /// <summary>A new order of the owner (stage 0), for a scenario that only needs "a record".</summary>
    public static async Task<Guid> OrderAsync(HttpClient owner)
    {
        var products = await OrdersApi.ProductsAsync(owner);
        var order = await OrdersApi.CreateOkAsync(owner, OrdersApi.Draft(Rawaq.Infrastructure.Seeding.CrmSeedCatalog.CustomerId(1), [OrdersApi.Item(products.Plain, 1)]));
        return OrdersApi.IdOf(order);
    }

    public static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string ownerType, Guid ownerId, byte[] content, string name = "photo.jpg", string kind = "photo", string mediaType = "image/jpeg", string? caption = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(ownerType), "ownerType");
        form.Add(new StringContent(ownerId.ToString()), "ownerId");
        form.Add(new StringContent(kind), "kind");
        if (caption is not null)
        {
            form.Add(new StringContent(caption), "caption");
        }

        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        form.Add(file, "file", name);
        return await client.PostAsync(Files, form);
    }

    public static async Task<JsonElement> UploadOkAsync(HttpClient client, string ownerType, Guid ownerId, byte[] content, string name = "photo.jpg", string kind = "photo")
    {
        var response = await UploadAsync(client, ownerType, ownerId, content, name, kind);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<HttpResponseMessage> PublicUploadAsync(HttpClient client, string url, byte[] content, string name = "photo.jpg", string? website = null)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", name);
        if (website is not null)
        {
            form.Add(new StringContent(website), "website");
        }

        return await client.PostAsync(url, form);
    }

    public static Task<HttpResponseMessage> SignAsync(HttpClient client, string ownerType, Guid ownerId, byte[] png, string signerName = "منى الحربي", string signerRole = "customer") =>
        client.PostAsJsonAsync($"{Files}/signatures", new { ownerType, ownerId, signerName, signerRole, image = "data:image/png;base64," + Convert.ToBase64String(png) });

    public static async Task<JsonElement> ListAsync(HttpClient client, string ownerType, Guid ownerId, string? kind = null)
    {
        var response = await client.GetAsync($"{Files}?ownerType={ownerType}&ownerId={ownerId}" + (kind is null ? string.Empty : $"&kind={kind}"));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items");
    }

    public static async Task<byte[]> ContentAsync(HttpClient client, Guid id, bool thumbnail = false)
    {
        var response = await client.GetAsync($"{Files}/{id}/{(thumbnail ? "thumbnail" : "content")}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadAsByteArrayAsync();
    }

    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, JsonElement attachment) =>
        IdentityApi.SendAsync(client, HttpMethod.Delete, $"{Files}/{IdOf(attachment)}", Etag(attachment));

    public static Guid IdOf(JsonElement item) => item.GetProperty("id").GetGuid();

    public static string Etag(JsonElement item) => $"\"{item.GetProperty("version").GetUInt32()}\"";

    public static async Task<string> CodeOf(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    /// <summary>A JPEG of the size asked for (left half red, right half blue), with an EXIF block (orientation and a GPS latitude) when <paramref name="orientation"/> is given.</summary>
    public static byte[] Jpeg(int width, int height, ushort? orientation = null)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var red = new SKPaint { Color = SKColors.Red };
            using var blue = new SKPaint { Color = SKColors.Blue };
            canvas.DrawRect(0, 0, width / 2f, height, red);
            canvas.DrawRect(width / 2f, 0, width / 2f, height, blue);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
        var jpeg = data.ToArray();
        return orientation is { } o ? WithExif(jpeg, o) : jpeg;
    }

    /// <summary>A PNG pad of 600 x 200: transparent, with a dark stroke unless <paramref name="blank"/>.</summary>
    public static byte[] Pad(bool blank = false, int width = 600, int height = 200)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            if (!blank)
            {
                using var pen = new SKPaint { Color = SKColors.Black, StrokeWidth = 6, IsStroke = true, IsAntialias = true };
                canvas.DrawLine(40, 150, 560, 50, pen);
                canvas.DrawLine(40, 50, 560, 150, pen);
            }
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public static byte[] Pdf() => "%PDF-1.4\n1 0 obj << /Type /Catalog >> endobj\ntrailer << /Root 1 0 R >>\n%%EOF\n"u8.ToArray();

    public static byte[] Heic() => [0, 0, 0, 0x18, .. "ftypheic"u8, 0, 0, 0, 0, .. "mif1heic"u8, 1, 2, 3, 4];

    /// <summary>Puts an APP1 EXIF block (big-endian TIFF: orientation, and a GPS IFD with a latitude reference) right after the start-of-image marker.</summary>
    public static byte[] WithExif(byte[] jpeg, ushort orientation)
    {
        byte[] tiff =
        [
            0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
            0x00, 0x02,
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, (byte)(orientation >> 8), (byte)orientation, 0x00, 0x00,
            0x88, 0x25, 0x00, 0x04, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x26,
            0x00, 0x00, 0x00, 0x00,
            0x00, 0x01,
            0x00, 0x01, 0x00, 0x02, 0x00, 0x00, 0x00, 0x02, (byte)'N', 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
        ];
        byte[] header = [.. "Exif"u8, 0, 0];
        var length = 2 + header.Length + tiff.Length;
        byte[] app1 = [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. header, .. tiff];
        return [.. jpeg[..2], .. app1, .. jpeg[2..]];
    }

    /// <summary>The size and EXIF origin of an image.</summary>
    public static (int Width, int Height, SKEncodedOrigin Origin, SKEncodedImageFormat Format) Describe(byte[] image)
    {
        using var codec = SKCodec.Create(new MemoryStream(image));
        Assert.NotNull(codec);
        return (codec.Info.Width, codec.Info.Height, codec.EncodedOrigin, codec.EncodedFormat);
    }

    /// <summary>The colour at a point of a decoded image (to check the orientation by where the red half went).</summary>
    public static SKColor ColorAt(byte[] image, int x, int y)
    {
        using var bitmap = SKBitmap.Decode(image);
        return bitmap.GetPixel(x, y);
    }

    public static bool Contains(byte[] haystack, ReadOnlySpan<byte> needle) => haystack.AsSpan().IndexOf(needle) >= 0;
}
