using System.Reflection;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// One-time QuestPDF setup: the Community license (free while the company revenue is under 1M USD, spec 13 decision 1) and the fonts, which are embedded
/// in this assembly (<c>Documents/Resources/Fonts</c>: Tajawal regular, medium, bold and Noto Kufi Arabic, SIL OFL), so the server needs no installed font.
/// </summary>
internal static class PdfFonts
{
    private static readonly object Gate = new();
    private static bool _ready;

    public static void EnsureReady()
    {
        if (_ready)
        {
            return;
        }

        lock (Gate)
        {
            if (_ready)
            {
                return;
            }

            QuestPDF.Settings.License = LicenseType.Community;
            var assembly = typeof(PdfFonts).Assembly;
            foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                FontManager.RegisterFontFromStream(stream);
            }

            _ready = true;
        }
    }

    private static readonly Lazy<string> LogoSvg = new(() =>
    {
        var assembly = typeof(PdfFonts).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("logo.svg", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    /// <summary>The kufic brand mark as SVG (148 x 340, charcoal; the same vector as rawaq-web's app-logo), drawn as vectors in the PDF.</summary>
    public static string Logo() => LogoSvg.Value;
}
