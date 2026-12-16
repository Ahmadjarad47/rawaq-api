using Rawaq.Domain.Catalog.Media;
using Rawaq.Infrastructure.Files;
using Rawaq.IntegrationTests.Files;
using SkiaSharp;

namespace Rawaq.IntegrationTests.Catalog.Media;

/// <summary>Part 28 (R5): a catalogue photo becomes WebP 480/960/1600 and a JPEG 1600 on white, upright and without EXIF; the size probe reads the header only. No database.</summary>
public sealed class SkiaCatalogPhotoTests
{
    private readonly SkiaImageProcessor _processor = new();

    [Fact]
    public void Jpeg_4000x3000_orientation6_gives_four_variants_upright()
    {
        var photo = _processor.ProcessCatalogPhoto(FilesApi.Jpeg(4000, 3000, orientation: 6));

        Assert.NotNull(photo);
        Assert.Equal(MediaVariants.For(MediaKind.Photo), photo.Variants.Select(v => v.Variant).ToArray());
        Assert.Equal((1200, 1600), (photo.Width, photo.Height));

        var w1600 = FilesApi.Describe(Content(photo, MediaVariant.W1600));
        Assert.Equal((1200, 1600, SKEncodedImageFormat.Webp), (w1600.Width, w1600.Height, w1600.Format));
        var jpg = FilesApi.Describe(Content(photo, MediaVariant.Jpg1600));
        Assert.Equal((1200, 1600, SKEncodedImageFormat.Jpeg, SKEncodedOrigin.TopLeft), (jpg.Width, jpg.Height, jpg.Format, jpg.Origin));
        var w960 = FilesApi.Describe(Content(photo, MediaVariant.W960));
        Assert.Equal(960, Math.Max(w960.Width, w960.Height));
        var w480 = FilesApi.Describe(Content(photo, MediaVariant.W480));
        Assert.Equal((360, 480), (w480.Width, w480.Height));

        foreach (var variant in new[] { MediaVariant.W480, MediaVariant.W960, MediaVariant.W1600 })
        {
            var bytes = Content(photo, variant);
            Assert.True(bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8), $"{variant} is a RIFF....WEBP file");
        }

        var upright = Content(photo, MediaVariant.Jpg1600);
        Assert.True(FilesApi.ColorAt(upright, 600, 100).Red > 200, "the red (left) half is on top after a 90 degree turn");
        Assert.True(FilesApi.ColorAt(upright, 600, 1500).Blue > 200, "the blue (right) half is at the bottom");
    }

    [Fact]
    public void Variants_carry_no_exif()
    {
        var photo = _processor.ProcessCatalogPhoto(FilesApi.Jpeg(2000, 1500, orientation: 6));

        Assert.NotNull(photo);
        Assert.All(photo.Variants, v => Assert.False(FilesApi.Contains(v.Content, "Exif\0\0"u8), $"{v.Variant} has no EXIF block"));
    }

    [Fact]
    public void Small_image_is_not_upscaled()
    {
        var photo = _processor.ProcessCatalogPhoto(FilesApi.Jpeg(900, 700));

        Assert.NotNull(photo);
        Assert.Equal((900, 700), (photo.Width, photo.Height));
        var w1600 = FilesApi.Describe(Content(photo, MediaVariant.W1600));
        Assert.Equal((900, 700), (w1600.Width, w1600.Height));
        var jpg = FilesApi.Describe(Content(photo, MediaVariant.Jpg1600));
        Assert.Equal((900, 700), (jpg.Width, jpg.Height));
        var w480 = FilesApi.Describe(Content(photo, MediaVariant.W480));
        Assert.Equal(480, Math.Max(w480.Width, w480.Height));
    }

    [Fact]
    public void Transparent_png_is_flattened_on_white()
    {
        var photo = _processor.ProcessCatalogPhoto(TransparentPng(1000, 800));

        Assert.NotNull(photo);
        var corner = FilesApi.ColorAt(Content(photo, MediaVariant.Jpg1600), 2, 2);
        Assert.True(corner is { Red: > 245, Green: > 245, Blue: > 245, Alpha: 255 }, $"the transparent corner is white, not {corner}");
        var webpCorner = FilesApi.ColorAt(Content(photo, MediaVariant.W1600), 2, 2);
        Assert.True(webpCorner is { Red: > 245, Green: > 245, Blue: > 245, Alpha: 255 }, $"the WebP corner is white too, not {webpCorner}");
        Assert.True(FilesApi.ColorAt(Content(photo, MediaVariant.Jpg1600), 500, 400).Green > 100, "the drawn square is kept");
    }

    [Fact]
    public void Garbage_returns_null()
    {
        Assert.Null(_processor.ProcessCatalogPhoto("not an image at all"u8.ToArray()));
        Assert.Null(_processor.ProcessCatalogPhoto([]));
        Assert.Null(_processor.ProcessCatalogPhoto(FilesApi.Pdf()));
    }

    [Fact]
    public void Probe_reads_png_and_jpeg_size_without_decoding()
    {
        Assert.Equal(new(1000, 800), _processor.Probe(TransparentPng(1000, 800)));
        Assert.Equal(new(4000, 3000), _processor.Probe(FilesApi.Jpeg(4000, 3000, orientation: 6)));

        var png = TransparentPng(1000, 800);
        Assert.Equal(new(1000, 800), _processor.Probe(png.AsSpan(0, 64)));

        Assert.Null(_processor.Probe("not an image at all"u8));
        Assert.Null(_processor.Probe([]));
    }

    private static byte[] Content(Rawaq.Application.Abstractions.Files.CatalogPhoto photo, MediaVariant variant) => photo.Variants.Single(v => v.Variant == variant).Content;

    /// <summary>A transparent PNG with an opaque green square in the middle.</summary>
    private static byte[] TransparentPng(int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var green = new SKPaint { Color = SKColors.Green };
            canvas.DrawRect(width / 4f, height / 4f, width / 2f, height / 2f, green);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
