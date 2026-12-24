using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Commands.ConvertQuote;

internal sealed class ConvertQuoteCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    ICustomerPhoneMatcher phones,
    IOrderNumbers numbers,
    IActivityLog activity,
    IClock clock,
    IEnumerable<IOrderCreatedObserver> observers) : ICommandHandler<ConvertQuoteCommand, ConvertQuoteResponse>
{
    private const string NewCustomerType = "individual";
    private const int DefaultLeadDays = 14;

    public async ValueTask<Result<ConvertQuoteResponse>> Handle(ConvertQuoteCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync("quote:" + command.Id, cancellationToken);
        var quote = await db.Quotes.Include(q => q.Lines).FirstOrDefaultAsync(q => q.Id == command.Id, cancellationToken);
        if (quote is null)
        {
            return QuoteErrors.NotFound;
        }

        if (!quote.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (quote.Status == QuoteStatus.Converted)
        {
            return QuoteErrors.AlreadyConverted;
        }

        if (quote.Lines.Count == 0)
        {
            return QuoteErrors.NoLines;
        }

        // R15: the products must still exist (an inactive one is fine).
        var productIds = quote.Lines.Select(l => l.ProductId).Distinct().ToList();
        var found = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id)).Select(p => p.Id).ToListAsync(cancellationToken);
        if (found.Count != productIds.Count)
        {
            return QuoteErrors.ProductMissing;
        }

        var now = clock.UtcNow;
        var today = clock.Today;
        var customer = await phones.FindAsync(quote.Phone, cancellationToken);
        var created = customer is null;
        if (customer is null)
        {
            if (await db.EnsureTypeAsync(NewCustomerType, null, cancellationToken) is { IsFailure: true } typeRefused)
            {
                return typeRefused.Error;
            }

            var made = Customer.Create(new CustomerDraft(
                quote.CustomerName, NewCustomerType, quote.Phone, quote.Email, quote.City, CustomerStatus.Active, "من عرض " + quote.No));
            if (made.IsFailure)
            {
                return made.Error;
            }

            customer = made.Value;
            db.Customers.Add(customer);
            activity.Write(ActivityKind.Customer, ActivityTexts.CustomerCreated(customer.Name), new ActivitySubject("customers", customer.Id));
        }
        else
        {
            customer.FillEmail(quote.Email);
            if (customer.Status != CustomerStatus.Active)
            {
                customer.Reactivate();
            }
        }

        var items = quote.Lines.OrderBy(l => l.LineNo)
            .Select(l => new OrderItemDraft(null, l.ProductId, l.Qty, decimal.Round(l.UnitPrice + l.AccessoriesPerDoor, 3), l.Color, l.Width, l.Height))
            .ToList();
        var notes = string.IsNullOrWhiteSpace(quote.Notes) ? quote.No : quote.No + " — " + quote.Notes.Trim();
        var draft = new OrderDraft(
            customer.Id,
            string.IsNullOrWhiteSpace(quote.City) ? "—" : quote.City.Trim(),
            quote.Eta is { } eta && eta >= today ? eta : today.AddDays(DefaultLeadDays),
            notes.Length > CrmRules.NotesMaxLength ? notes[..CrmRules.NotesMaxLength] : notes,
            items);
        var order = Order.Create(await numbers.NextAsync(today, cancellationToken), draft, today, now);
        if (order.IsFailure)
        {
            return order.Error;
        }

        // Quote tracking: the order keeps the link the customer got when the request was sent.
        if (quote.TrackingToken is { } trackingToken)
        {
            order.Value.AdoptTrackingToken(trackingToken);
        }

        var wasExpired = quote.IsExpired(today);
        if (quote.Convert(order.Value.Id, now) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        db.Orders.Add(order.Value);
        activity.Write(ActivityKind.Order, ActivityTexts.OrderFromQuote(order.Value.No, quote.No), new ActivitySubject("orders", order.Value.Id, order.Value.No));

        // Part 27: the parts that react to a new order (the tracking link message) add their rows to this save.
        foreach (var observer in observers)
        {
            await observer.OnOrderCreatedAsync(order.Value, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ConvertQuoteResponse(quote.Id, quote.No, order.Value.Id, order.Value.No, customer.Id, created, wasExpired, quote.Version);
    }
}
