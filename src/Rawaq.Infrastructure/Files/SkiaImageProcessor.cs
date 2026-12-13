using Rawaq.Application.Abstractions.Files;
using Rawaq.Domain.Files;
using SkiaSharp;

namespace Rawaq.Infrastructure.Files;

/// <summary>
/// The <see cref="IImageProcessor"/> on SkiaSharp (MIT; spec 15 decision 2). A photo is decoded (a big JPEG already scaled down by the decoder), turned upright from its EXIF origin, scaled to at most
/// 2560 px on the longest side and encoded again: JPEG quality 85 on white, or PNG when it came as PNG. A signature keeps its size and stays PNG, and its ink share is measured. Re-encoding writes
/// no metadata, so the EXIF block (camera, GPS) is gone. The thumbnail is a JPEG of at most 320 px on white.
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    private const int PhotoQuality = 85;
    private const int ThumbnailQuality = 75;

    private static readonly SKSamplingOptions Sampling = new(SKCubicResampler.Mitchell);

    public ProcessedImage? Process(byte[] content, ImageProfile profile)
    {
        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            return null;
        }

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > AttachmentLimits.MaxPixels)
        {
            return null;
        }

        using var decoded = Decode(codec, profile == ImageProfile.Photo ? AttachmentLimits.MaxImageSide : int.MaxValue);
        if (decoded is null)
        {
            return null;
        }

        using var upright = Orient(decoded, codec.EncodedOrigin);
        var png = profile == ImageProfile.Signature || codec.EncodedFormat == SKEncodedImageFormat.Png;
        using var stored = profile == ImageProfile.Photo ? Fit(upright, AttachmentLimits.MaxImageSide) : upright.Copy();
        var bytes = png ? Encode(stored, SKEncodedImageFormat.Png, 100) : Encode(OnWhite(stored), SKEncodedImageFormat.Jpeg, PhotoQuality, dispose: true);
        using var small = Fit(stored, AttachmentLimits.ThumbnailSide);
        var thumbnail = Encode(OnWhite(small), SKEncodedImageFormat.Jpeg, ThumbnailQuality, dispose: true);
        var ink = profile == ImageProfile.Signature ? Ink(stored) : 0d;
        return new ProcessedImage(bytes, png ? AttachmentLimits.Png : AttachmentLimits.Jpeg, stored.Width, stored.Height, thumbnail, ink);
    }

    /// <summary>Decodes to RGBA; a JPEG much larger than <paramref name="maxSide"/> is decoded at 1/2, 1/4 or 1/8 straight away (less memory), never below the side asked for.</summary>
    private static SKBitmap? Decode(SKCodec codec, int maxSide)
    {
        var info = codec.Info;
        var size = new SKSizeI(info.Width, info.Height);
        var longest = Math.Max(info.Width, info.Height);
        if (longest > maxSide)
        {
            var scaled = codec.GetScaledDimensions((float)maxSide / longest);
            if (Math.Max(scaled.Width, scaled.Height) >= maxSide)
            {
                size = scaled;
            }
        }

        var bitmap = new SKBitmap(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
        if (result is SKCodecResult.Success or SKCodecResult.IncompleteInput)
        {
            return bitmap;
        }

        bitmap.Dispose();
        return null;
    }

    /// <summary>Applies the EXIF origin: the stored image is upright and carries no orientation tag.</summary>
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft)
        {
            return source.Copy();
        }

        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (w, h) = swap ? (source.Height, source.Width) : (source.Width, source.Height);
        var target = new SKBitmap(new SKImageInfo(w, h, source.ColorType, source.AlphaType));
        using var canvas = new SKCanvas(target);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(w, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(w, h);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, h);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Scale(-1, 1);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(w, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(w, h);
                canvas.Scale(1, -1);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, h);
                canvas.RotateDegrees(270);
                break;
        }

        canvas.DrawBitmap(source, 0, 0, Sampling);
        canvas.Flush();
        return target;
    }

    /// <summary>A copy no longer than <paramref name="maxSide"/> on its longest side (the same size when it already fits).</summary>
    private static SKBitmap Fit(SKBitmap source, int maxSide)
    {
        var longest = Math.Max(source.Width, source.Height);
        if (longest <= maxSide)
        {
            return source.Copy();
        }

        var scale = (double)maxSide / longest;
        var size = new SKSizeI(Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale)));
        return source.Resize(new SKImageInfo(size.Width, size.Height, source.ColorType, source.AlphaType), Sampling);
    }

    /// <summary>The image over a white background (JPEG has no transparency).</summary>
    private static SKBitmap OnWhite(SKBitmap source)
    {
        var target = new SKBitmap(new SKImageInfo(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.White);
        canvas.DrawBitmap(source, 0, 0, Sampling);
        canvas.Flush();
        return target;
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality, bool dispose = false)
    {
        try
        {
            using var image = SKImage.FromBitmap(bitmap);
            using var encoded = image.Encode(format, quality);
            return encoded.ToArray();
        }
        finally
        {
            if (dispose)
            {
                bitmap.Dispose();
            }
        }
    }

    /// <summary>The share of pixels that are ink: visibly dark once laid over white (R12).</summary>
    private static double Ink(SKBitmap bitmap)
    {
        using var flat = OnWhite(bitmap);
        var pixels = flat.GetPixelSpan();
        long ink = 0;
        for (var i = 0; i + 3 < pixels.Length; i += 4)
        {
            var luminance = (0.299 * pixels[i]) + (0.587 * pixels[i + 1]) + (0.114 * pixels[i + 2]);
            if (luminance < 200)
            {
                ink++;
            }
        }

        return (double)ink / ((long)flat.Width * flat.Height);
    }
}
