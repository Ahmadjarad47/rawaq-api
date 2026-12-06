using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Identity.Audit.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Audit.Queries.GetAudit;

internal sealed class GetAuditQueryHandler(IApplicationDbContext db) : IQueryHandler<GetAuditQuery, CursorPage<AuditEntryResponse>>
{
    public async ValueTask<Result<CursorPage<AuditEntryResponse>>> Handle(GetAuditQuery query, CancellationToken cancellationToken)
    {
        var page = await db.AuditLog.AsNoTracking().Apply(query.Filter)
            .ToCursorPageAsync(query.After, query.Limit, e => e.At, e => e.Id, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var items = page.Value.Items
            .Select(e => new AuditEntryResponse(e.Id, e.At, e.ActorId, e.ActorName, e.Action, e.Target, e.Details, e.Category))
            .ToList();
        return new CursorPage<AuditEntryResponse>(items, page.Value.NextCursor, page.Value.HasMore);
    }
}
