using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Infrastructure.Documents;

/// <summary><see cref="IQrCodeRenderer"/> with the same drawing as the door stickers.</summary>
public sealed class QrCodeRenderer : IQrCodeRenderer
{
    public string Svg(string text) => StickerQr.Svg(text);
}
