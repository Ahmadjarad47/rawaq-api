using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetStickerSheetPdf;

internal sealed class GetStickerSheetPdfQueryHandler(IApplicationDbContext db, IPublicSiteLinks links, IDocumentRenderer renderer) : IQueryHandler<GetStickerSheetPdfQuery, PdfFile>
{
    public async ValueTask<Result<PdfFile>> Handle(GetStickerSheetPdfQuery query, CancellationToken cancellationToken)
    {
        if (StickerLayouts.Parse(query.Layout) is not { IsSuccess: true } parsed)
        {
            return ExportErrors.InvalidLayout;
        }

        var orderId = query.OrderId;
        var orderNo = await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => o.No).FirstOrDefaultAsync(cancellationToken);
        if (orderNo is null)
        {
            return OrderErrors.NotFound;
        }

        var units = db.DoorUnits.AsNoTracking().Where(u => u.OrderId == orderId && u.Active);
        if (query.UnitIds is { Count: > 0 } wanted)
        {
            units = units.Where(u => wanted.Contains(u.Id));
        }

        var rows = await units.OrderBy(u => u.LineNo).ThenBy(u => u.UnitNo)
            .Select(u => new { u.Code, u.PublicToken, u.ProductNameAr, u.ProductNameEn, u.Width, u.Height, u.LineNo, u.UnitNo }).ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return DoorUnitErrors.NoneForOrder;
        }

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var labels = rows.Select(r => new StickerLabel(
            r.Code,
            links.Door(r.PublicToken),
            r.ProductNameAr,
            r.ProductNameEn,
            r.Width is { } w && r.Height is { } h ? string.Create(CultureInfo.InvariantCulture, $"{w} × {h}") : null,
            r.LineNo,
            r.UnitNo)).ToList();

        var document = new StickerSheetDocument(parsed.Value, orderNo, labels, settings.Company, settings.Contact, query.CutLines);
        return new PdfFile($"stickers-{orderNo}.pdf", renderer.RenderStickerSheet(document));
    }
}
