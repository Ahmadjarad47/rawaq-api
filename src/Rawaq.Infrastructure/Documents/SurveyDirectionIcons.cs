using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Documents;

/// <summary>
/// The small plan-view icons of the survey sheet (spec 21 section 6): the wall with its opening, the leaf drawn open and the arc it sweeps; a double door has two leaves and a sliding door two
/// panels with arrows. "Left" is the hinge side seen from the room, "in" opens into the room (up in the icon), "out" is the same flipped over the wall. Drawn as SVG so they stay sharp at any zoom.
/// </summary>
internal static class SurveyDirectionIcons
{
    private const string Ink = "#3A3A37";
    private const string Soft = "#8A877F";

    public static string For(OpeningDirection direction) => direction switch
    {
        OpeningDirection.LeftIn => Svg(Swing()),
        OpeningDirection.RightIn => Svg(Mirror(Swing())),
        OpeningDirection.LeftOut => Svg(Flip(Swing())),
        OpeningDirection.RightOut => Svg(Flip(Mirror(Swing()))),
        OpeningDirection.Double => Svg(Double()),
        _ => Svg(Sliding()),
    };

    private static string Svg(string body) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" width=\"24\" height=\"24\">{body}</svg>";

    // A single leaf hinged on the left, opening up: the wall (with the gap), the leaf at 90 degrees and its dashed arc.
    private static string Swing() =>
        $"<path d=\"M2 19H5M18 19H22\" stroke=\"{Ink}\" stroke-width=\"2.4\" stroke-linecap=\"butt\" fill=\"none\"/>"
        + $"<path d=\"M5 19V6\" stroke=\"{Ink}\" stroke-width=\"1.8\" stroke-linecap=\"round\" fill=\"none\"/>"
        + $"<path d=\"M5 6A13 13 0 0 1 18 19\" stroke=\"{Soft}\" stroke-width=\"1\" stroke-dasharray=\"1.6 1.6\" fill=\"none\"/>";

    private static string Double() =>
        $"<path d=\"M2 19H5M19 19H22\" stroke=\"{Ink}\" stroke-width=\"2.4\" fill=\"none\"/>"
        + $"<path d=\"M5 19V12M19 19V12\" stroke=\"{Ink}\" stroke-width=\"1.8\" stroke-linecap=\"round\" fill=\"none\"/>"
        + $"<path d=\"M5 12A7 7 0 0 1 12 19M19 12A7 7 0 0 0 12 19\" stroke=\"{Soft}\" stroke-width=\"1\" stroke-dasharray=\"1.6 1.6\" fill=\"none\"/>";

    private static string Sliding() =>
        $"<path d=\"M2 19H4M20 19H22\" stroke=\"{Ink}\" stroke-width=\"2.4\" fill=\"none\"/>"
        + $"<rect x=\"4\" y=\"14.4\" width=\"10\" height=\"2.2\" rx=\"0.6\" fill=\"{Ink}\"/>"
        + $"<rect x=\"10\" y=\"18.2\" width=\"10\" height=\"2.2\" rx=\"0.6\" fill=\"{Soft}\"/>"
        + $"<path d=\"M7 8H17M7 8l2.4-2.4M7 8l2.4 2.4M17 8l-2.4-2.4M17 8l-2.4 2.4\" stroke=\"{Ink}\" stroke-width=\"1.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\" fill=\"none\"/>";

    private static string Mirror(string body) => $"<g transform=\"translate(24 0) scale(-1 1)\">{body}</g>";

    private static string Flip(string body) => $"<g transform=\"translate(0 24) scale(1 -1)\">{body}</g>";
}
