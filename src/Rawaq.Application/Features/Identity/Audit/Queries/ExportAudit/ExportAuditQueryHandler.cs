using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Identity.Audit.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Audit.Queries.ExportAudit;

internal sealed class ExportAuditQueryHandler(IApplicationDbContext db, ExportFileBuilder files) : IQueryHandler<ExportAuditQuery, ExportFile>
{
    private const int MaxRows = 10_000;

    private static readonly ExportColumn[] Columns =
    [
        new("التاريخ", "التاريخ", ExportColumnType.DateTime),
        new("المنفّذ", "المنفّذ", ExportColumnType.Text),
        new("الإجراء", "الإجراء", ExportColumnType.Text),
        new("الهدف", "الهدف", ExportColumnType.Text),
        new("التفاصيل", "التفاصيل", ExportColumnType.Text),
    ];

    public async ValueTask<Result<ExportFile>> Handle(ExportAuditQuery query, CancellationToken cancellationToken)
    {
        if (ExportFormats.Parse(query.Format) is not { IsSuccess: true } format)
        {
            return ExportErrors.InvalidFormat;
        }

        var entries = await db.AuditLog.AsNoTracking().Apply(query.Filter)
            .OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
            .Take(MaxRows)
            .Select(e => new { e.At, e.ActorName, e.Action, e.Target, e.Details })
            .ToListAsync(cancellationToken);

        var rows = entries.Select(e => (IReadOnlyList<object?>)[e.At, e.ActorName, e.Action, e.Target, e.Details]).ToList();

        var f = query.Filter;
        var filters = ExportFilters.Describe(
            ("الفئة", f.Category),
            ("الإجراء", f.Action),
            ("من", f.From?.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)),
            ("إلى", f.To?.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture)),
            ("بحث", f.Q));
        return await files.BuildAsync(format.Value, "audit-log", new ExportTable("سجل التدقيق", filters, Columns, rows), cancellationToken);
    }
}
