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
        var quoteNo = TrackingRules.NormalizeQuoteNo(command.OrderNo);
        var no = quoteNo is null ? TrackingRules.NormalizeOrderNo(command.OrderNo) : null;
        var failed = new List<string>();
        if (quoteNo is null && no is null)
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
        if (quoteNo is not null)
        {
            return await QuoteTokenAsync(quoteNo, candidates, cancellationToken) is { } quoteToken ? new TrackingLookupResponse(quoteToken) : TrackingErrors.NotFound;
        }

        var token = await (from o in db.Orders.AsNoTracking()
                           where o.No == no && o.TrackingToken != null
                           join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                           where candidates.Contains(EF.Property<string>(c, "PhoneDigits"))
                           select o.TrackingToken).FirstOrDefaultAsync(cancellationToken);
        return token is null ? TrackingErrors.NotFound : new TrackingLookupResponse(token);
    }

    /// <summary>Quote tracking: the key of a quote typed by its number with the phone it was sent with. A converted quote answers with its order's key (the same one unless the office made a new link), only while the phone is the order customer's.</summary>
    private async Task<string?> QuoteTokenAsync(string quoteNo, List<string> candidates, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.AsNoTracking()
            .Where(q => q.No == quoteNo && candidates.Contains(EF.Property<string>(q, "PhoneDigits")))
            .Select(q => new { q.Status, q.OrderId, q.TrackingToken })
            .FirstOrDefaultAsync(cancellationToken);
        if (quote is null)
        {
            return null;
        }

        if (quote.Status != QuoteStatus.Converted)
        {
            return quote.TrackingToken;
        }

        // The order may have moved to another customer since: like the order-number lookup, the phone must be its customer's now.
        return await (from o in db.Orders.AsNoTracking()
                      where o.Id == quote.OrderId
                      join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                      where candidates.Contains(EF.Property<string>(c, "PhoneDigits"))
                      select o.TrackingToken).FirstOrDefaultAsync(cancellationToken);
    }
}
