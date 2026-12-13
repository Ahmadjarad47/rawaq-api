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
                              o.InvoiceNo,
                              o.InvoicedAt,
                              o.ProjectId,
                              o.Phase,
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

        var items = (await ItemsAsync(db, [id], cancellationToken)).GetValueOrDefault(id, []);
        var payments = (await PaymentsAsync(db, [id], cancellationToken)).GetValueOrDefault(id, []);
        var quote = await db.Quotes.AsNoTracking().Where(q => q.OrderId == id).Select(q => new OrderQuoteRef(q.Id, q.No)).FirstOrDefaultAsync(cancellationToken);
        var project = root.ProjectId is { } projectId
            ? await db.ContractProjects.AsNoTracking().Where(p => p.Id == projectId).Select(p => new OrderProjectRef(p.Id, p.No, p.Name)).FirstOrDefaultAsync(cancellationToken)
            : null;

        var doorUnits = await db.DoorUnits.AsNoTracking().Where(u => u.OrderId == id).GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Ends = g.Max(u => (DateOnly?)u.WarrantyEndsOn) }).FirstOrDefaultAsync(cancellationToken);
        var openTickets = await db.ServiceTickets.AsNoTracking()
            .CountAsync(t => t.OrderId == id && (t.Status == Rawaq.Domain.Aftersales.ServiceTicketStatus.Open || t.Status == Rawaq.Domain.Aftersales.ServiceTicketStatus.Scheduled), cancellationToken);

        var review = await db.Reviews.AsNoTracking().Where(r => r.OrderId == id)
            .Select(r => new Rawaq.Application.Features.Aftersales.Reviews.Common.OrderReviewSummary(r.Status, r.Rating == null ? null : (int?)r.Rating)).FirstOrDefaultAsync(cancellationToken);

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
            root.InvoiceNo,
            root.InvoicedAt,
            items,
            payments,
            quote,
            project,
            new OrderDoorUnitsSummary(doorUnits?.Count ?? 0, doorUnits?.Ends, openTickets),
            root.Phase,
            root.StageChangedAt,
            root.CompletedAt,
            root.CancelledAt,
            root.CreatedAt,
            root.Version,
            review);
    }

    /// <summary>The lines of the given orders with their product names, in line order, in one query (the list's <c>include=items</c> and the detail share it).</summary>
    public static async Task<Dictionary<Guid, IReadOnlyList<OrderItemResponse>>> ItemsAsync(IApplicationDbContext db, IReadOnlyCollection<Guid> orderIds, CancellationToken cancellationToken)
    {
        var rows = await (from i in db.Set<OrderItem>().AsNoTracking()
                          where orderIds.Contains(i.OrderId)
                          join p in db.Products.AsNoTracking() on i.ProductId equals p.Id
                          orderby i.OrderId, i.LineNo
                          select new { i.OrderId, Item = new OrderItemResponse(i.Id, i.LineNo, i.ProductId, p.Name, p.NameEn, i.Color, i.Width, i.Height, i.Qty, i.UnitPrice, i.Qty * i.UnitPrice) })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.OrderId).ToDictionary(g => g.Key, g => (IReadOnlyList<OrderItemResponse>)[.. g.Select(r => r.Item)]);
    }

    /// <summary>The payments of the given orders, oldest first, in one query.</summary>
    public static async Task<Dictionary<Guid, IReadOnlyList<OrderPaymentResponse>>> PaymentsAsync(IApplicationDbContext db, IReadOnlyCollection<Guid> orderIds, CancellationToken cancellationToken)
    {
        var rows = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => orderIds.Contains(p.OrderId))
            .OrderBy(p => p.OrderId).ThenBy(p => p.PaidOn).ThenBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .Select(p => new { p.OrderId, Payment = new OrderPaymentResponse(p.Id, p.Amount, p.PaidOn, p.Method, p.ReceiptNo, p.Note, p.CreatedAt) })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.OrderId).ToDictionary(g => g.Key, g => (IReadOnlyList<OrderPaymentResponse>)[.. g.Select(r => r.Payment)]);
    }
}
