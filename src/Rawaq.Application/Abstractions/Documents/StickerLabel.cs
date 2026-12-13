namespace Rawaq.Application.Abstractions.Documents;

/// <summary>One door sticker: the unit code, the URL the QR code carries (<c>{BaseUrl}/d/{token}</c> and nothing else), the product in both languages and its size text (for example <c>90 x 210 cm</c>, null when unknown).</summary>
public sealed record StickerLabel(string Code, string Url, string ProductNameAr, string ProductNameEn, string? SizeText, int LineNo, int UnitNo);
