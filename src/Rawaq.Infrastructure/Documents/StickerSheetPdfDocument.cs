using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The door sticker sheet (spec 19 section 6, the house style of part 13: the charcoal ink, Noto Kufi for the name, Tajawal for the rest, the logo). Every label is bilingual, Arabic above and English below, because
/// whoever scans it may be the customer or a worker. It is monochrome on purpose (a thermal printer has no colour): a QR code (charcoal on white, error correction M, quiet zone around it, carrying only the public door
/// URL), the logo and the company name, "Scan for warranty and service" in both languages, the unit code in a fixed-width face (each character in its own equal cell), the product and size, and the company phone.
/// <para>
/// <c>a4-24</c>: A4 with 3 x 8 labels of 63.5 x 33.9 mm on the margins of ready-made label paper (7.21 mm left and right, 12.9 mm top and bottom, 2.54 mm between columns, none between rows), 24 per page; a hairline of guide lines
/// is printed only when asked. <c>label-100x60</c>: one 100 x 60 mm page per label, the same design scaled. The first label of every order line has a light rule across its top, so a sheet is read line by line.
/// The page margins outside the labels carry a small caption (order, page) that does not touch any label.
/// </para>
/// </summary>
public sealed class StickerSheetPdfDocument(StickerSheetDocument sheet, bool cutLines = false) : IDocument
{
    private const float PerPage = StickerLayouts.A4PerSheet;
    private const int Columns = 3;
    private const int Rows = 8;
    private const float LabelWidthMm = 63.5f;
    private const float LabelHeightMm = 33.9f;
    private const float ColumnGapMm = 2.54f;
    private const float SideMarginMm = (210f - ((Columns * LabelWidthMm) + ((Columns - 1) * ColumnGapMm))) / 2f;
    private const float VerticalMarginMm = (297f - (Rows * LabelHeightMm)) / 2f;
    private const float ThermalScale = 1.56f;

    private static readonly Color Guide = Color.FromHex("#C9C5BC");

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"Door stickers {sheet.OrderNo}",
        Author = sheet.Company.NameEn,
        Creator = "Rawaq",
        Subject = sheet.OrderNo,
    };

    public void Compose(IDocumentContainer container)
    {
        PdfFonts.EnsureReady();
        if (sheet.Layout == StickerLayout.Label100x60)
        {
            foreach (var label in sheet.Labels)
            {
                container.Page(page =>
                {
                    page.Size(100f, 60f, Unit.Millimetre);
                    page.Margin(0);
                    page.DefaultTextStyle(x => x.FontFamily(DocumentTheme.BodyFont).FontColor(DocumentTheme.Ink));
                    page.ContentFromLeftToRight();
                    page.Content().Element(c => Label(c, label, ThermalScale, firstOfLine: IsFirstOfLine(label)));
                });
            }

            return;
        }

        var pages = (int)Math.Ceiling(sheet.Labels.Count / PerPage);
        for (var p = 0; p < pages; p++)
        {
            var slice = sheet.Labels.Skip(p * (int)PerPage).Take((int)PerPage).ToList();
            var number = p + 1;
            container.Page(page =>
            {
                page.Size(new PageSize(210f, 297f, Unit.Millimetre));
                page.MarginHorizontal(SideMarginMm, Unit.Millimetre);
                page.MarginTop(VerticalMarginMm, Unit.Millimetre);
                page.MarginBottom(VerticalMarginMm - 0.2f, Unit.Millimetre);
                page.DefaultTextStyle(x => x.FontFamily(DocumentTheme.BodyFont).FontColor(DocumentTheme.Ink));
                page.ContentFromLeftToRight();
                page.Content().Column(grid =>
                {
                    for (var row = 0; row < Rows; row++)
                    {
                        grid.Item().Height(LabelHeightMm, Unit.Millimetre).Row(line =>
                        {
                            for (var col = 0; col < Columns; col++)
                            {
                                var index = (row * Columns) + col;
                                if (col > 0)
                                {
                                    line.RelativeItem();
                                }

                                var cell = line.ConstantItem(LabelWidthMm, Unit.Millimetre).Height(LabelHeightMm, Unit.Millimetre);
                                if (index < slice.Count)
                                {
                                    var label = slice[index];
                                    var framed = cutLines ? cell.Border(0.25f).BorderColor(Guide) : cell;
                                    framed.Element(c => Label(c, label, 1f, firstOfLine: IsFirstOfLine(label)));
                                }
                            }
                        });
                    }
                });

                // The caption sits in the margins, where no label is.
                page.Foreground().Column(margins =>
                {
                    margins.Item().Height(VerticalMarginMm, Unit.Millimetre).AlignMiddle().AlignCenter().Text(text => Caption(text, number, pages));
                });
            });
        }
    }

    private static bool IsFirstOfLine(StickerLabel label) => label.UnitNo == 1;

    private void Caption(TextDescriptor text, int number, int pages)
    {
        text.DefaultTextStyle(x => x.FontSize(6.5f).FontColor(DocumentTheme.Muted));
        text.Span(string.Create(CultureInfo.InvariantCulture, $"{sheet.OrderNo}  ·  {sheet.Labels.Count}  ·  {number}/{pages}"));
        text.Span("   |   ");
        text.Span("ورقة ستيكرات الأبواب · Door stickers sheet  —  اطبع بحجم 100% / Print at 100%");
    }

    /// <summary>
    /// One sticker laid out in a 63.5 x 33.9 mm box and multiplied by <paramref name="scale"/> (1 for the paper sheet, 1.56 for the 100 x 60 label). The QR is on the left (25 mm, quiet zone included), the
    /// text in the column on its right.
    /// </summary>
    private void Label(IContainer container, StickerLabel label, float scale, bool firstOfLine)
    {
        float Mm(float value) => value * scale;
        var qrBox = Mm(25.2f);
        var company = sheet.Company;

        container.Background(Colors.White).Padding(Mm(1.9f), Unit.Millimetre).AlignMiddle().Layers(layers =>
        {
            layers.PrimaryLayer().Row(row =>
            {
                row.ConstantItem(qrBox, Unit.Millimetre).AlignMiddle().Height(qrBox, Unit.Millimetre).Svg(StickerQr.Svg(label.Url));
                row.ConstantItem(Mm(1.6f), Unit.Millimetre);
                row.RelativeItem().Column(text =>
                {
                    text.Spacing(Mm(0.5f), Unit.Millimetre);
                    text.Item().Row(brand =>
                    {
                        brand.AutoItem().Height(Mm(6.4f), Unit.Millimetre).Width(Mm(6.4f), Unit.Millimetre).Image(PdfFonts.Logo()).FitArea();
                        brand.ConstantItem(Mm(1.4f), Unit.Millimetre);
                        brand.RelativeItem().AlignMiddle().Column(name =>
                        {
                            name.Item().AlignCenter().Text(company.NameAr).FontFamily(DocumentTheme.HeadingFont).FontSize(9.6f * scale).Bold().LineHeight(1.05f);
                            name.Item().AlignCenter().Text(company.NameEn.ToUpperInvariant()).FontSize(5.2f * scale).FontColor(DocumentTheme.Muted).LetterSpacing(0.18f).Bold();
                        });
                    });

                    text.Item().PaddingTop(Mm(0.5f), Unit.Millimetre).BorderTop(0.5f).BorderColor(DocumentTheme.Ink).PaddingTop(Mm(0.8f), Unit.Millimetre).Column(scan =>
                    {
                        scan.Item().AlignCenter().Text("امسح للضمان والصيانة").FontFamily(DocumentTheme.HeadingFont).FontSize(6.6f * scale).Bold().LineHeight(1.15f);
                        scan.Item().AlignCenter().Text("Scan for warranty & service").FontSize(5.9f * scale).FontColor(DocumentTheme.Ink2).LineHeight(1.1f);
                    });

                    text.Item().PaddingTop(Mm(0.6f), Unit.Millimetre).Element(c => FixedCode(c, label.Code, scale));

                    text.Item().Column(product =>
                    {
                        product.Item().AlignCenter().Text(Shorten(label.ProductNameAr, 26)).FontSize(6.6f * scale).Bold().LineHeight(1.1f);
                        product.Item().AlignCenter().Text(Shorten(label.ProductNameEn, 30) + (label.SizeText is { } size ? "  ·  " + size + " cm" : string.Empty))
                            .FontSize(5.6f * scale).FontColor(DocumentTheme.Ink2).LineHeight(1.1f);
                    });

                    if (!string.IsNullOrWhiteSpace(sheet.Contact.Phone))
                    {
                        text.Item().AlignCenter().Text(DocumentText.Ltr(sheet.Contact.Phone)).FontSize(6.2f * scale).Bold().FontColor(DocumentTheme.Ink2);
                    }
                });
            });

            if (firstOfLine)
            {
                // A light rule across the top of the first sticker of every line (spec 19 section 6.5).
                layers.Layer().AlignTop().OffsetY(Mm(-1.2f), Unit.Millimetre).LineHorizontal(0.6f).LineColor(DocumentTheme.TotalsMuted);
            }
        });
    }

    /// <summary>The unit code with every character in a cell of the same width (a fixed-width face from the embedded Tajawal), shrunk to fit the column.</summary>
    private static void FixedCode(IContainer container, string code, float scale)
    {
        const float ColumnMm = 32.4f;
        var cell = Math.Min(1.95f, (ColumnMm - 0.4f) / Math.Max(code.Length, 1)) * scale;
        var size = cell / scale / 1.95f * 7.3f * scale;
        container.AlignCenter().Row(row =>
        {
            foreach (var ch in code)
            {
                row.ConstantItem(cell, Unit.Millimetre).AlignCenter().Text(ch.ToString()).FontSize(size).Bold().FontColor(DocumentTheme.Ink);
            }
        });
    }

    private static string Shorten(string text, int max) => text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
}
