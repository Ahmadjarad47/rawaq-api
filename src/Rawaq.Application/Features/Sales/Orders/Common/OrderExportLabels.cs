using Rawaq.Application.Common.Export;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The Arabic labels and UI colors of the order status key and the stage in the Excel export (the CSV keeps the keys).</summary>
internal static class OrderExportLabels
{
    public static ExportStatus Status(string key) => key switch
    {
        "pending" => new(key, "قيد الانتظار", ExportTone.Warn),
        "in-progress" => new(key, "قيد التنفيذ", ExportTone.Info),
        "completed" => new(key, "مكتمل", ExportTone.Ok),
        "overdue" => new(key, "متأخر", ExportTone.Bad),
        "cancelled" => new(key, "ملغي", ExportTone.Neutral),
        _ => new(key, key, ExportTone.Neutral),
    };

    public static ExportStatus Stage(int stage) => new(OrderStages.Key(stage), OrderStages.Name(stage).Ar, ExportTone.Neutral);
}
