using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetStickerSheetPdf;

/// <summary>
/// The QR sticker sheet of an order (spec 19 R20, R21): <c>Layout</c> <c>a4-24</c> (the default, 24 labels per A4 page) or <c>label-100x60</c> (one page per label); <c>UnitIds</c> prints only some of the doors.
/// The file is <c>stickers-ORD-YYYY-NNNNN.pdf</c>; the stickers are always bilingual. Generated on every request, never cached (it carries the secret tokens).
/// </summary>
public sealed record GetStickerSheetPdfQuery(Guid OrderId, string? Layout, IReadOnlyList<Guid>? UnitIds, bool CutLines = false) : IQuery<PdfFile>;
