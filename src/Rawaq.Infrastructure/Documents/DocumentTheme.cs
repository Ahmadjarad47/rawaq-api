using QuestPDF.Infrastructure;

namespace Rawaq.Infrastructure.Documents;

/// <summary>The identity of every document (spec 13 section 6): charcoal and linen, the UI status colors, Noto Kufi Arabic for headings and Tajawal for the text.</summary>
internal static class DocumentTheme
{
    public const string HeadingFont = "Noto Kufi Arabic";
    public const string BodyFont = "Tajawal";

    public static readonly Color Ink = Color.FromHex("#1C1C1A");
    public static readonly Color Ink2 = Color.FromHex("#3A3A37");
    public static readonly Color Muted = Color.FromHex("#6B6A64");
    public static readonly Color Line = Color.FromHex("#E2DCD0");
    public static readonly Color Soft = Color.FromHex("#EBE6DC");
    public static readonly Color Linen = Color.FromHex("#F2EDE4");
    public static readonly Color Card = Color.FromHex("#FAF8F3");
    public static readonly Color HeaderTint = Color.FromHex("#EFE9DE");
    public static readonly Color Zebra = Color.FromHex("#FCFAF6");
    public static readonly Color TotalsMuted = Color.FromHex("#D6D1C7");
    public static readonly Color TotalsLine = Color.FromHex("#4A4A45");

    public static readonly Color Ok = Color.FromHex("#2F8A62");
    public static readonly Color OkSoft = Color.FromHex("#E1F1E8");
    public static readonly Color Info = Color.FromHex("#3E7EB6");
    public static readonly Color InfoSoft = Color.FromHex("#E4EEF8");
    public static readonly Color Bad = Color.FromHex("#C8493D");
    public static readonly Color BadSoft = Color.FromHex("#FBE9E6");
}
