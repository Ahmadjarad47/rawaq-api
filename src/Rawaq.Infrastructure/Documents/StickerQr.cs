using System.Globalization;
using System.Text;
using QRCoder;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The QR code of a door sticker (spec 19 section 6.3 and 6.4): error correction level M, charcoal modules on a white square with the standard quiet zone (4 modules) around them, drawn as one SVG path so it stays sharp at any
/// print size. The code carries the given URL and nothing else.
/// </summary>
internal static class StickerQr
{
    public const string Ink = "#1C1C1A";
    private const int QuietModules = 4;

    /// <summary>The number of modules per side, quiet zone included, of the code for <paramref name="text"/> (to size the drawing).</summary>
    public static int ModulesFor(string text) => Matrix(text).Size;

    public static string Svg(string text)
    {
        var (rows, size) = Matrix(text);
        var path = new StringBuilder();
        for (var y = 0; y < size; y++)
        {
            // One horizontal run per stretch of dark modules keeps the path short.
            for (var x = 0; x < size;)
            {
                if (!rows[y][x])
                {
                    x++;
                    continue;
                }

                var start = x;
                while (x < size && rows[y][x])
                {
                    x++;
                }

                path.Append(CultureInfo.InvariantCulture, $"M{start} {y}h{x - start}v1h-{x - start}z");
            }
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {size} {size}\" shape-rendering=\"crispEdges\"><rect width=\"{size}\" height=\"{size}\" fill=\"#FFFFFF\"/><path d=\"{path}\" fill=\"{Ink}\"/></svg>");
    }

    /// <summary>The module matrix with the quiet zone (added here when the library did not).</summary>
    private static (bool[][] Rows, int Size) Matrix(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var source = data.ModuleMatrix;

        // The top-left module of a code without a quiet zone is the corner of the first finder pattern: dark.
        var hasQuiet = !source[0][0];
        var margin = hasQuiet ? 0 : QuietModules;
        var size = source.Count + (margin * 2);
        var rows = new bool[size][];
        for (var y = 0; y < size; y++)
        {
            rows[y] = new bool[size];
            var sy = y - margin;
            if (sy < 0 || sy >= source.Count)
            {
                continue;
            }

            for (var x = 0; x < size; x++)
            {
                var sx = x - margin;
                rows[y][x] = sx >= 0 && sx < source.Count && source[sy][sx];
            }
        }

        return (rows, size);
    }
}
