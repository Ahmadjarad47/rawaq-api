using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Rawaq.Infrastructure.Documents;

/// <summary>Where a text sits in its box, relative to the reading direction of the page: the start is the right edge in Arabic and the left edge in English.</summary>
internal enum TextSide
{
    Start = 0,
    End = 1,
    Center = 2,
}

/// <summary>Direction-aware helpers: QuestPDF aligns elements to physical sides, the documents need "start" and "end" so Arabic and English mirror each other.</summary>
internal static class PdfLayout
{
    /// <summary>A text that follows the reading direction (its own side), returned so its style can be chained.</summary>
    public static TextSpanDescriptor Txt(this IContainer container, string text, TextSide side = TextSide.Start)
    {
        TextSpanDescriptor? span = null;
        container.Text(descriptor =>
        {
            switch (side)
            {
                case TextSide.End:
                    descriptor.AlignEnd();
                    break;
                case TextSide.Center:
                    descriptor.AlignCenter();
                    break;
                default:
                    descriptor.AlignStart();
                    break;
            }

            span = descriptor.Span(text);
        });
        return span!;
    }

    /// <summary>Puts a shrink-to-fit element at the end of the line (the left edge in Arabic).</summary>
    public static void ToEnd(this IContainer container, Action<IContainer> content) =>
        container.Row(row =>
        {
            row.RelativeItem();
            content(row.AutoItem());
        });

    /// <summary>Puts a shrink-to-fit element at the start of the line (the right edge in Arabic).</summary>
    public static void ToStart(this IContainer container, Action<IContainer> content) =>
        container.Row(row =>
        {
            content(row.AutoItem());
            row.RelativeItem();
        });
}
