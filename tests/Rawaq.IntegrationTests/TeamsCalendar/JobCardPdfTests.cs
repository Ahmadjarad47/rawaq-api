using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;
using Rawaq.Infrastructure.Documents;
using Rawaq.IntegrationTests.Aftersales;
using UglyToad.PdfPig;
using ZXing;
using ZXing.Common;

namespace Rawaq.IntegrationTests.TeamsCalendar;

/// <summary>
/// The job card and the day sheet themselves (spec 16 section 6), no database: the QR decodes back to the technician app link (S16.12), the page counts, and the sample files the owner looks at
/// (<c>RAWAQ_SAMPLES_DIR=docs/modules/samples dotnet test --filter JobCardPdfTests</c>; <c>RAWAQ_PREVIEW_DIR</c> also writes PNG previews).
/// </summary>
public sealed class JobCardPdfTests
{
    private const string Base = "https://rawaqkw.test";

    private static readonly CompanyInfo Company = new("رواق للأبواب", "Rawaq Doors", "الكويت — الشويخ الصناعية", "Kuwait — Shuwaikh Industrial", "123456", null, null);
    private static readonly ContactInfo Contact = new("+965 2222 3333", "96522223333", "info@rawaq.example");

    static JobCardPdfTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.EnableDetailedLayoutErrors = true;
    }

    internal static JobCardDocument Card(DocumentLanguage language, TeamKind kind = TeamKind.Installation, int lines = 3, bool installed = true)
    {
        var id = Guid.CreateVersion7();
        var arabic = language == DocumentLanguage.Ar;
        var doors = Enumerable.Range(1, lines).Select(n => new JobCardDoor(
            n,
            arabic ? (n % 2 == 0 ? "باب خشب حديث" : "باب كلاسيك منقوش") : (n % 2 == 0 ? "Modern wood door" : "Classic engraved door"),
            arabic ? (n % 2 == 0 ? "جوزي" : "أبيض") : (n % 2 == 0 ? "Walnut" : "White"),
            n % 2 == 0 ? "100 × 220" : "90 × 210",
            n + 1,
            installed ? [.. Enumerable.Range(1, n + 1).Select(u => $"ORD-2026-00042-{n}-{u}")] : [])).ToList();
        return new JobCardDocument(
            language, id, "ORD-2026-00042", kind, JobStatus.Planned, new DateOnly(2026, 12, 15), JobWindow.Am,
            arabic ? "عبدالرحمن العتيبي" : "Abdulrahman Al-Otaibi", "+965 9900 1122",
            arabic ? "فيلا القرين — قطعة 4، شارع 12، منزل 7" : "Qurain villa — block 4, street 12, house 7",
            kind == TeamKind.Delivery ? (arabic ? "فريق التوصيل أ" : "Delivery team A") : (arabic ? "فريق التركيب أ" : "Installation team A"),
            arabic ? ["محمد علي", "إبراهيم حسن", "سامي نور"] : ["Mohammad Ali", "Ibrahim Hassan", "Sami Nour"],
            arabic ? "الاتصال بالعميل قبل الوصول بنص ساعة. الدخول من الباب الخلفي." : "Call the customer half an hour before. Use the back entrance.",
            arabic ? "الأبواب الداخلية فقط؛ باب المدخل بطلب منفصل." : "Inner doors only; the entrance door is a separate order.",
            doors, $"{Base}/tech/jobs/{id}", Company, Contact);
    }

    internal static DaySheetDocument Sheet(DocumentLanguage language, int jobs = 2)
    {
        var cards = Enumerable.Range(0, jobs).Select(i => Card(language, TeamKind.Delivery, 2 + i, installed: false)).ToList();
        var rows = cards.Select((c, i) => new DaySheetRow(i == 0 ? JobWindow.Am : JobWindow.Pm, "delivery", c.OrderNo, c.CustomerName, c.CustomerPhone, c.Address, 5, c.JobNotes)).ToList();
        rows.Add(new DaySheetRow(JobWindow.Pm, "service", "SRV-2026-00007", language == DocumentLanguage.Ar ? "منى الحربي" : "Muna Al-Harbi", "+965 9900 3344", "Salmiya", null, null));
        return new DaySheetDocument(language, new DateOnly(2026, 12, 15), language == DocumentLanguage.Ar ? "فريق التوصيل أ" : "Delivery team A", TeamKind.Delivery,
            ["خالد العنزي", "ناصر الهاجري"], 2, rows, cards, Company, Contact);
    }

    private static int Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.NumberOfPages;
    }

    [Theory]
    [InlineData(DocumentLanguage.Ar)]
    [InlineData(DocumentLanguage.En)]
    public void S16_12_the_qr_of_the_card_decodes_to_the_technician_app_link_of_the_job(DocumentLanguage language)
    {
        var card = Card(language);
        var png = new JobCardPdfDocument(card).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 220 }).First();

        Assert.Equal([$"{Base}/tech/jobs/{card.JobId}"], Decode(png));
    }

    [Fact]
    public void The_card_fits_one_page_and_the_day_sheet_has_a_summary_page_and_a_page_per_job()
    {
        Assert.Equal(1, Pages(new JobCardPdfDocument(Card(DocumentLanguage.Ar)).GeneratePdf()));
        Assert.Equal(3, Pages(new DaySheetPdfDocument(Sheet(DocumentLanguage.Ar)).GeneratePdf()));
        Assert.Equal(1, Pages(new DaySheetPdfDocument(Sheet(DocumentLanguage.En, 0) with { Rows = [] }).GeneratePdf()));
    }

    [Fact]
    public void Write_the_sample_job_cards_when_asked()
    {
        if (Environment.GetEnvironmentVariable("RAWAQ_SAMPLES_DIR") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "job-card-installation-ar.pdf"), new JobCardPdfDocument(Card(DocumentLanguage.Ar)).GeneratePdf());
        File.WriteAllBytes(Path.Combine(folder, "job-card-delivery-en.pdf"), new JobCardPdfDocument(Card(DocumentLanguage.En, TeamKind.Delivery, installed: false)).GeneratePdf());
        File.WriteAllBytes(Path.Combine(folder, "day-sheet-ar.pdf"), new DaySheetPdfDocument(Sheet(DocumentLanguage.Ar)).GeneratePdf());

        if (Environment.GetEnvironmentVariable("RAWAQ_PREVIEW_DIR") is { Length: > 0 } previews)
        {
            Directory.CreateDirectory(previews);
            var settings = new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 110 };
            File.WriteAllBytes(Path.Combine(previews, "card-ar.png"), new JobCardPdfDocument(Card(DocumentLanguage.Ar)).GenerateImages(settings).First());
            File.WriteAllBytes(Path.Combine(previews, "card-en.png"), new JobCardPdfDocument(Card(DocumentLanguage.En, TeamKind.Delivery, installed: false)).GenerateImages(settings).First());
            File.WriteAllBytes(Path.Combine(previews, "day-ar.png"), new DaySheetPdfDocument(Sheet(DocumentLanguage.Ar)).GenerateImages(settings).First());
        }
    }

    private static List<string> Decode(byte[] png)
    {
        var (rgba, width, height) = PngDecoder.Decode(png);
        var reader = new ZXing.Multi.QrCode.QRCodeMultiReader();
        var source = new RGBLuminanceSource(rgba, width, height, RGBLuminanceSource.BitmapFormat.RGBA32);
        var hints = new Dictionary<DecodeHintType, object> { [DecodeHintType.TRY_HARDER] = true };
        return [.. (reader.decodeMultiple(new BinaryBitmap(new HybridBinarizer(source)), hints) ?? []).Select(r => r.Text)];
    }
}
