using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.MasterData;
using Rawaq.Infrastructure.Documents;
using UglyToad.PdfPig;
using ZXing;
using ZXing.Common;


namespace Rawaq.IntegrationTests.Aftersales;

/// <summary>
/// The door sticker sheet itself (spec 19 section 6), no database needed: the page counts of both layouts (S19.16), the QR codes decoding back to their URLs (S19.17), and the sample files the owner looks at
/// (<c>RAWAQ_SAMPLES_DIR=docs/modules/samples dotnet test --filter StickerSheetPdfTests</c>).
/// </summary>
public sealed class StickerSheetPdfTests
{
    private const string Base = "https://rawaqkw.test";

    static StickerSheetPdfTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.EnableDetailedLayoutErrors = true;
    }

    private static readonly CompanyInfo Company = new("رواق", "Rawaq", "الكويت", "Kuwait", null, null, null);
    private static readonly ContactInfo Contact = new("+965 2222 3333", "96522223333", "info@rawaq.example");

    internal static string TokenOf(int n) => Guid.NewGuid().ToString("N")[..28] + n.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);

    internal static StickerSheetDocument Sheet(StickerLayout layout, int count, bool cutLines = false)
    {
        var labels = new List<StickerLabel>();
        for (var i = 0; i < count; i++)
        {
            var line = (i / 4) + 1;
            var unit = (i % 4) + 1;
            labels.Add(new StickerLabel(
                $"ORD-2026-00042-{line}-{unit}",
                $"{Base}/d/{TokenOf(i)}",
                line % 2 == 0 ? "باب خشب حديث" : "باب كلاسيك منقوش",
                line % 2 == 0 ? "Modern wood door" : "Classic engraved door",
                line % 2 == 0 ? "100 × 220" : "90 × 210",
                line,
                unit));
        }

        return new StickerSheetDocument(layout, "ORD-2026-00042", labels, Company, Contact, cutLines);
    }

    private static int Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.NumberOfPages;
    }

    [Theory]
    [InlineData(StickerLayout.A424, 1, 1)]
    [InlineData(StickerLayout.A424, 24, 1)]
    [InlineData(StickerLayout.A424, 25, 2)]
    [InlineData(StickerLayout.A424, 48, 2)]
    [InlineData(StickerLayout.A424, 49, 3)]
    [InlineData(StickerLayout.Label100x60, 1, 1)]
    [InlineData(StickerLayout.Label100x60, 7, 7)]
    public void The_sheet_has_the_pages_of_its_layout(StickerLayout layout, int labels, int pages)
    {
        var pdf = new StickerSheetPdfDocument(Sheet(layout, labels)).GeneratePdf();

        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4), StringComparison.Ordinal);
        Assert.Equal(pages, Pages(pdf));
    }

    [Fact]
    public void The_thermal_label_page_is_100_by_60_mm()
    {
        var pdf = new StickerSheetPdfDocument(Sheet(StickerLayout.Label100x60, 1)).GeneratePdf();

        using var document = PdfDocument.Open(pdf);
        var page = document.GetPage(1);
        Assert.Equal(100 * 72 / 25.4, page.Width, 0.5);
        Assert.Equal(60 * 72 / 25.4, page.Height, 0.5);
    }

    [Theory]
    [InlineData(StickerLayout.A424, 24)]
    [InlineData(StickerLayout.A424, 10)]
    [InlineData(StickerLayout.Label100x60, 3)]
    public void S19_17_every_qr_on_the_sheet_decodes_to_the_public_door_url(StickerLayout layout, int count)
    {
        var sheet = Sheet(layout, count);
        var decoded = new HashSet<string>();
        foreach (var png in new StickerSheetPdfDocument(sheet).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 300 }))
        {
            decoded.UnionWith(Decode(png));
        }

        Assert.Equal(sheet.Labels.Select(l => l.Url).ToHashSet(), decoded);
    }

    [Fact]
    public void Write_the_sample_sticker_sheets_when_asked()
    {
        if (Environment.GetEnvironmentVariable("RAWAQ_SAMPLES_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "stickers-a4.pdf"), new StickerSheetPdfDocument(Sheet(StickerLayout.A424, 26)).GeneratePdf());
        File.WriteAllBytes(Path.Combine(folder, "stickers-label-100x60.pdf"), new StickerSheetPdfDocument(Sheet(StickerLayout.Label100x60, 4)).GeneratePdf());

        if (Environment.GetEnvironmentVariable("RAWAQ_PREVIEW_DIR") is { Length: > 0 } previews)
        {
            Directory.CreateDirectory(previews);
            var settings = new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 220 };
            var a4 = new StickerSheetPdfDocument(Sheet(StickerLayout.A424, 26), cutLines: true).GenerateImages(settings).ToList();
            File.WriteAllBytes(Path.Combine(previews, "a4-page1.png"), a4[0]);
            File.WriteAllBytes(Path.Combine(previews, "a4-page2.png"), a4[1]);
            File.WriteAllBytes(Path.Combine(previews, "label-1.png"), new StickerSheetPdfDocument(Sheet(StickerLayout.Label100x60, 2)).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 300 }).First());
        }
    }

    private static IEnumerable<string> Decode(byte[] png)
    {
        var (rgba, width, height) = PngDecoder.Decode(png);
        var reader = new ZXing.Multi.QrCode.QRCodeMultiReader();
        var source = new RGBLuminanceSource(rgba, width, height, RGBLuminanceSource.BitmapFormat.RGBA32);
        var hints = new Dictionary<DecodeHintType, object> { [DecodeHintType.TRY_HARDER] = true };
        var results = reader.decodeMultiple(new BinaryBitmap(new HybridBinarizer(source)), hints) ?? [];
        return results.Select(r => r.Text);
    }
}
