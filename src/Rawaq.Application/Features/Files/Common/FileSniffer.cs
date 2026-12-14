using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>R4: the type of a file from its first bytes (never from the name or what the browser said). HEIC is recognised only to be refused with a clear message.</summary>
internal static class FileSniffer
{
    public const string Heic = "image/heic";

    private static readonly string[] HeifBrands = ["heic", "heix", "hevc", "hevx", "heim", "heis", "mif1", "msf1", "avif"];

    /// <summary>The detected type (<c>image/jpeg</c>, <c>image/png</c>, <c>image/webp</c>, <c>application/pdf</c>, <c>image/heic</c>) or null when it is none of them.</summary>
    public static string? Detect(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
        {
            return AttachmentLimits.Jpeg;
        }

        if (b.Length >= 8 && b[..8].SequenceEqual((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return AttachmentLimits.Png;
        }

        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8))
        {
            return AttachmentLimits.Webp;
        }

        if (b.Length >= 5 && b[..5].SequenceEqual("%PDF-"u8))
        {
            return AttachmentLimits.Pdf;
        }

        if (b.Length >= 12 && b[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = System.Text.Encoding.ASCII.GetString(b[8..12]);
            if (HeifBrands.Contains(brand, StringComparer.Ordinal))
            {
                return Heic;
            }
        }

        return null;
    }
}
