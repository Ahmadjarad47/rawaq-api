using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>Everything the sticker sheet PDF prints (spec 19 section 6). The stickers are always bilingual, so there is no language. <c>Labels</c> are in line and unit order. <c>CutLines</c> adds hairline guide lines around the labels of the A4 sheet (off for ready-made label paper).</summary>
public sealed record StickerSheetDocument(StickerLayout Layout, string OrderNo, IReadOnlyList<StickerLabel> Labels, CompanyInfo Company, ContactInfo Contact, bool CutLines = false);
