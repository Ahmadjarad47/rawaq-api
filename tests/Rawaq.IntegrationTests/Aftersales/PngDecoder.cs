using System.IO.Compression;

namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>A small decoder for the PNG pages QuestPDF renders (8-bit gray, RGB, gray+alpha or RGBA, not interlaced), so a test can hand the pixels to a QR reader.</summary>
internal static class PngDecoder
{
    /// <summary>The image as RGBA bytes (four per pixel, top row first), its width and height.</summary>
    public static (byte[] Rgba, int Width, int Height) Decode(byte[] png)
    {
        using var input = new MemoryStream(png);
        var signature = new byte[8];
        input.ReadExactly(signature);
        int width = 0, height = 0, colorType = 0;
        using var data = new MemoryStream();
        var header = new byte[8];
        while (input.Read(header, 0, 8) == 8)
        {
            var length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
            var type = System.Text.Encoding.ASCII.GetString(header, 4, 4);
            var chunk = new byte[length];
            input.ReadExactly(chunk);
            input.Seek(4, SeekOrigin.Current);
            switch (type)
            {
                case "IHDR":
                    width = (chunk[0] << 24) | (chunk[1] << 16) | (chunk[2] << 8) | chunk[3];
                    height = (chunk[4] << 24) | (chunk[5] << 16) | (chunk[6] << 8) | chunk[7];
                    Assert.Equal(8, chunk[8]);
                    colorType = chunk[9];
                    Assert.Equal(0, chunk[12]);
                    break;
                case "IDAT":
                    data.Write(chunk);
                    break;
            }
        }

        var channels = colorType switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new NotSupportedException($"PNG color type {colorType}") };
        data.Position = 0;
        using var inflated = new ZLibStream(data, CompressionMode.Decompress);
        var stride = width * channels;
        var raw = new byte[height * stride];
        var previous = new byte[stride];
        var line = new byte[stride];
        for (var y = 0; y < height; y++)
        {
            var filter = inflated.ReadByte();
            inflated.ReadExactly(line);
            for (var x = 0; x < stride; x++)
            {
                var left = x >= channels ? line[x - channels] : 0;
                var up = previous[x];
                var upLeft = x >= channels ? previous[x - channels] : 0;
                line[x] = (byte)(line[x] + filter switch
                {
                    0 => 0,
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => throw new NotSupportedException($"PNG filter {filter}"),
                });
            }

            Array.Copy(line, 0, raw, y * stride, stride);
            Array.Copy(line, previous, stride);
        }

        var rgba = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            var s = i * channels;
            var (r, g, b, a) = channels switch
            {
                1 => (raw[s], raw[s], raw[s], (byte)255),
                2 => (raw[s], raw[s], raw[s], raw[s + 1]),
                3 => (raw[s], raw[s + 1], raw[s + 2], (byte)255),
                _ => (raw[s], raw[s + 1], raw[s + 2], raw[s + 3]),
            };

            // Composite over white, so a transparent page reads as paper.
            rgba[(i * 4) + 0] = (byte)(((r * a) + (255 * (255 - a))) / 255);
            rgba[(i * 4) + 1] = (byte)(((g * a) + (255 * (255 - a))) / 255);
            rgba[(i * 4) + 2] = (byte)(((b * a) + (255 * (255 - a))) / 255);
            rgba[(i * 4) + 3] = 255;
        }

        return (rgba, width, height);
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var (pa, pb, pc) = (Math.Abs(p - a), Math.Abs(p - b), Math.Abs(p - c));
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
