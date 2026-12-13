using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.MarginWatch.Queries.ExportMarginWatch;

internal sealed class ExportMarginWatchQueryHandler(MarginWatchLoader loader, IClock clock, ExportFileBuilder files) : IQueryHandler<ExportMarginWatchQuery, ExportFile>
{
    private const int MaxRows = 10_000;

    private static readonly ExportColumn[] Columns =
    [
        new("kind", "النوع", ExportColumnType.Status),
        new("no", "المستند", ExportColumnType.Text),
        new("customer", "العميل", ExportColumnType.Text),
        new("product", "المنتج", ExportColumnType.Text),
        new("color", "اللون", ExportColumnType.Text),
        new("size", "المقاس", ExportColumnType.Text),
        new("qty", "الكمية", ExportColumnType.Count),
        new("price", "السعر", ExportColumnType.Money),
        new("cost", "التكلفة", ExportColumnType.Money),
        new("margin", "الهامش", ExportColumnType.Percent),
        new("marginBefore", "الهامش قبل", ExportColumnType.Percent),
        new("loss", "الخسارة", ExportColumnType.Money, Total: true),
        new("reason", "السبب", ExportColumnType.Text),
    ];

    public async ValueTask<Result<ExportFile>> Handle(ExportMarginWatchQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        var data = await loader.LoadAsync(null, cancellationToken);
        var list = MarginWatchView.Apply(data.Evaluate(), query.Filter).Take(MaxRows);
        var rows = list.Select(r => (IReadOnlyList<object?>)
        [
            r.Kind == MarginWatchKinds.Quote ? new ExportStatus(r.Kind, "عرض سعر", ExportTone.Info) : new ExportStatus(r.Kind, "طلب", ExportTone.Neutral),
            r.DocNo,
            r.CustomerName,
            r.ProductName,
            r.Color,
            r.Width is { } w && r.Height is { } h ? $"{w}×{h}" : null,
            r.Qty,
            r.Price,
            r.UnitCost,
            new ExportToned(r.Margin, r.Margin < 0 || r.Price <= 0 ? ExportTone.Bad : ExportTone.Warn),
            r.MarginBefore,
            r.LossKwd,
            r.Drivers.Count == 0 ? "السعر منخفض" : string.Join("، ", r.Drivers.Select(d => d.Name)),
        ]).ToList();

        var f = query.Filter;
        var filters = ExportFilters.Describe(("الحد", data.Settings.MinMarginPercent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%"), ("النوع", f.Kind), ("هامش حتى", f.MaxMargin?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)), ("الفرز", f.Sort));
        return await files.BuildAsync(format.Value, $"margin-watch-{clock.Today:yyyy-MM-dd}", new ExportTable("تنبيه الهامش", filters, Columns, rows), cancellationToken);
    }
}
