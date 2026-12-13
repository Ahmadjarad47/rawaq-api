using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.LookupTracking;

internal sealed class LookupTrackingCommandHandler(IApplicationDbContext db) : ICommandHandler<LookupTrackingCommand, TrackingLookupResponse>
{
    public async ValueTask<Result<TrackingLookupResponse>> Handle(LookupTrackingCommand command, CancellationToken cancellationToken)
    {
        var no = TrackingRules.NormalizeOrderNo(command.OrderNo);
        var failed = new List<string>();
        if (no is null)
        {
            failed.Add("orderNo");
        }

        if (!TrackingRules.IsLookupPhone(command.Phone))
        {
            failed.Add("phone");
        }

        if (failed.Count > 0)
        {
            return TrackingErrors.LookupInvalid(failed);
        }

        var candidates = PhoneKey.Candidates(command.Phone).ToList();
        var token = await (from o in db.Orders.AsNoTracking()
                           where o.No == no && o.TrackingToken != null
                           join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                           where candidates.Contains(EF.Property<string>(c, "PhoneDigits"))
                           select o.TrackingToken).FirstOrDefaultAsync(cancellationToken);
        return token is null ? TrackingErrors.NotFound : new TrackingLookupResponse(token);
    }
}
