using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// Reads one order as the API shows it (the detail and the answer of every write): the root with its customer, the lines with their product names, the
/// payments and the quote it came from. Four small indexed reads, no tracking, so it also sees what the caller just saved in the same transaction.
/// </summary>
internal static class OrderReader
{
    public static async Task<OrderResponse?> LoadAsync(IApplicationDbContext db, Guid id, DateOnly today, CancellationToken cancellationToken)
    {
        var root = await (from o in db.Orders.AsNoTracking()
                          where o.Id == id
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          select new
                          {
                              o.Id,
                              o.No,
                              o.CustomerId,
                              CustomerName = c.Name,
                              CustomerPhone = c.Phone,
                              o.Site,
                              o.Status,
                              o.Stage,
                              o.OrderDate,
                              o.DueDate,
                              o.DoorCount,
                              o.Total,
                              o.Paid,
                              o.Notes,
                              o.StageChangedAt,
                              o.CompletedAt,
                              o.CancelledAt,
                              o.CreatedAt,
                              o.Version,
                          }).FirstOrDefaultAsync(cancellationToken);
        if (root is null)
        {
            return null;
        }

        var items = await (from i in db.Set<OrderItem>().AsNoTracking()
                           where i.OrderId == id
                           join p in db.Products.AsNoTracking() on i.ProductId equals p.Id
                           orderby i.LineNo
                           select new OrderItemResponse(i.Id, i.LineNo, i.ProductId, p.Name, p.NameEn, i.Color, i.Width, i.Height, i.Qty, i.UnitPrice, i.Qty * i.UnitPrice))
            .ToListAsync(cancellationToken);
        var payments = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => p.OrderId == id)
            .OrderBy(p => p.PaidOn).ThenBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .Select(p => new OrderPaymentResponse(p.Id, p.Amount, p.PaidOn, p.Method, p.Note, p.CreatedAt))
            .ToListAsync(cancellationToken);
        var quote = await db.Quotes.AsNoTracking().Where(q => q.OrderId == id).Select(q => new OrderQuoteRef(q.Id, q.No)).FirstOrDefaultAsync(cancellationToken);

        return new OrderResponse(
            root.Id,
            root.No,
            root.CustomerId,
            root.CustomerName,
            root.CustomerPhone,
            root.Site,
            root.Status,
            OrderRules.StatusKey(root.Status, root.DueDate, today),
            root.Stage,
            OrderStages.Key(root.Stage),
            root.OrderDate,
            root.DueDate,
            OrderRules.LateDays(root.Status, root.DueDate, today),
            root.DoorCount,
            root.Total,
            root.Paid,
            root.Total - root.Paid,
            OrderRules.PaymentState(root.Total, root.Paid),
            root.Notes,
            items,
            payments,
            quote,
            root.StageChangedAt,
            root.CompletedAt,
            root.CancelledAt,
            root.CreatedAt,
            root.Version);
    }
}
