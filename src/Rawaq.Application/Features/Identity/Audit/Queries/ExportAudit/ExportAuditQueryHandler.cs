using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Csv;
using Rawaq.Application.Features.Identity.Audit.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Audit.Queries.ExportAudit;

internal sealed class ExportAuditQueryHandler(IApplicationDbContext db) : IQueryHandler<ExportAuditQuery, CsvFile>
{
    private const int MaxRows = 10_000;

    private static readonly string[] Header = ["التاريخ", "المنفّذ", "الإجراء", "الهدف", "التفاصيل"];

    public async ValueTask<Result<CsvFile>> Handle(ExportAuditQuery query, CancellationToken cancellationToken)
    {
        var entries = await db.AuditLog.AsNoTracking().Apply(query.Filter)
            .OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
            .Take(MaxRows)
            .Select(e => new { e.At, e.ActorName, e.Action, e.Target, e.Details })
            .ToListAsync(cancellationToken);

        var rows = entries.Select(e => (IReadOnlyList<string?>)
        [
            e.At.ToString("O", CultureInfo.InvariantCulture),
            e.ActorName,
            e.Action,
            e.Target,
            e.Details,
        ]);
        return CsvBuilder.Build("audit-log.csv", Header, rows);
    }
}
