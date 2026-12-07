using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Analytics.Hits.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Analytics.Hits.Queries.GetHits;

/// <summary>The day is a range on <c>at</c> (so the partition of the month is the only one read) and the exact <c>day</c>; the page is the keyset over <c>(at DESC, id DESC)</c> of part 00.</summary>
internal sealed class GetHitsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetHitsQuery, CursorPage<HitResponse>>
{
    public async ValueTask<Result<CursorPage<HitResponse>>> Handle(GetHitsQuery query, CancellationToken cancellationToken)
    {
        var start = KuwaitDays.StartOf(query.Day);
        var end = KuwaitDays.EndOf(query.Day);
        var day = query.Day;
        var page = await db.PageHits.AsNoTracking()
            .Where(h => h.At >= start && h.At < end && h.Day == day)
            .ToCursorPageAsync(query.After, query.Limit, h => h.At, h => h.Id, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var items = page.Value.Items
            .Select(h => new HitResponse(h.Id.ToString(), h.At.ToUnixTimeMilliseconds(), h.Page, h.Source, h.Device, h.Region, h.Step, h.NewSession, h.SessionId))
            .ToList();
        return new CursorPage<HitResponse>(items, page.Value.NextCursor, page.Value.HasMore);
    }
}
