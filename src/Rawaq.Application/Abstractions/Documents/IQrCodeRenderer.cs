namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Draws a text as a QR code (SVG).</summary>
public interface IQrCodeRenderer
{
    string Svg(string text);
}
