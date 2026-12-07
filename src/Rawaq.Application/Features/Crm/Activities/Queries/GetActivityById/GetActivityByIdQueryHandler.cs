using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Activities.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Activities.Queries.GetActivityById;

internal sealed class GetActivityByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetActivityByIdQuery, ActivityItem>
{
    public async ValueTask<Result<ActivityItem>> Handle(GetActivityByIdQuery query, CancellationToken cancellationToken)
    {
        var activity = await db.Activities.AsNoTracking().FirstOrDefaultAsync(a => a.Id == query.Id, cancellationToken);
        return activity is null ? ActivityErrors.NotFound : activity.ToItem();
    }
}
