using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.LookupTracking;

internal sealed class LookupTrackingCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, TrackingMessenger tracking) : ICommandHandler<LookupTrackingCommand, TrackingLookupResponse>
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

        if (!string.IsNullOrWhiteSpace(command.Email) && !CrmRules.IsEmail(command.Email))
        {
            failed.Add("email");
        }

        if (failed.Count > 0)
        {
            return TrackingErrors.LookupInvalid(failed);
        }

        var candidates = PhoneKey.Candidates(command.Phone).ToList();
        if (quoteNo is not null)
        {
            return await QuoteTokenAsync(quoteNo, candidates, command.Email, cancellationToken) is { } quoteToken ? new TrackingLookupResponse(quoteToken) : TrackingErrors.NotFound;
        }

        return await OrderTokenAsync(db.Orders.Where(o => o.No == no), candidates, command.Email, cancellationToken) is { } token ? new TrackingLookupResponse(token) : TrackingErrors.NotFound;
    }

    /// <summary>The key of the order while the phone is its customer's; keeps the e-mail when the customer has none.</summary>
    private async Task<string?> OrderTokenAsync(IQueryable<Order> orders, List<string> candidates, string? email, CancellationToken cancellationToken)
    {
        var found = await (from o in orders.AsNoTracking()
                           where o.TrackingToken != null
                           join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                           where candidates.Contains(EF.Property<string>(c, "PhoneDigits"))
                           select new { Order = new TrackedOrder(o.Id, o.No, o.Status, o.TrackingToken, o.CustomerId), HasEmail = c.Email != null }).FirstOrDefaultAsync(cancellationToken);
        if (found is null)
        {
            return null;
        }

        if (!found.HasEmail && !string.IsNullOrWhiteSpace(email))
        {
            var customer = await db.Customers.FirstAsync(c => c.Id == found.Order.CustomerId, cancellationToken);
            customer.FillEmail(email);
            var (settings, lang) = await tracking.SettingsAsync(cancellationToken);
            if (settings.MsgCreated)
            {
                await tracking.QueueAsync(found.Order, TrackingTemplates.Link, TrackingKeys.EmailGiven(found.Order.Id), lang, null, cancellationToken, emailOnly: true);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return found.Order.Token;
    }

    /// <summary>Quote tracking: the key of a quote typed by its number with the phone it was sent with. A converted quote answers with its order's key (the same one unless the office made a new link), only while the phone is the order customer's.</summary>
    private async Task<string?> QuoteTokenAsync(string quoteNo, List<string> candidates, string? email, CancellationToken cancellationToken)
    {
        var quote = await db.Quotes.AsNoTracking()
            .Where(q => q.No == quoteNo && q.Source != QuoteSource.Contact && candidates.Contains(EF.Property<string>(q, "PhoneDigits")))
            .Select(q => new { q.Id, q.Status, q.OrderId, q.TrackingToken, HasEmail = q.Email != null })
            .FirstOrDefaultAsync(cancellationToken);
        if (quote is null)
        {
            return null;
        }

        if (quote.Status != QuoteStatus.Converted)
        {
            if (quote.TrackingToken is not null && !quote.HasEmail && !string.IsNullOrWhiteSpace(email))
            {
                var kept = await db.Quotes.FirstAsync(q => q.Id == quote.Id, cancellationToken);
                if (kept.FillEmail(email))
                {
                    await tracking.QueueQuoteReceivedAsync(kept, cancellationToken, emailGivenLater: true);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
            }

            return quote.TrackingToken;
        }

        // The order may have moved to another customer since: like the order-number lookup, the phone must be its customer's now.
        return await OrderTokenAsync(db.Orders.Where(o => o.Id == quote.OrderId), candidates, email, cancellationToken);
    }
}
