using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Common.Time;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Statements.Common;

/// <summary>
/// Builds the account statement of a customer (spec 20 R21 to R23). The debit is the invoice of an order (on the Kuwait day it was issued, for the order total; a cancelled
/// order's invoice is void and not counted), the credit is a payment (on the day it was paid, on any order, invoiced or not). The opening balance is everything before
/// <c>from</c>; the running balance follows every row. A release of retention is a row with no amount. The retention held is the retention of the projects not yet released,
/// as a percentage of what was invoiced up to <c>to</c>; what is due now is the closing balance less that.
/// </summary>
internal static class StatementBuilder
{
    private sealed record OrderFact(Guid Id, string No, OrderStatus Status, Guid? ProjectId, string? Phase, string? InvoiceNo, DateTimeOffset? InvoicedAt, DateOnly OrderDate, decimal Total, decimal Paid);

    private sealed record PaymentFact(Guid OrderId, string ReceiptNo, decimal Amount, DateOnly PaidOn);

    private sealed record Event(DateOnly Date, int Order, StatementLineKind Kind, string Ref, string? OrderNo, string? ProjectNo, string? Phase, decimal Debit, decimal Credit);

    public static async Task<Result<StatementResponse>> BuildAsync(
        IApplicationDbContext db, Guid customerId, DateOnly from, DateOnly to, Guid? projectId, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.AsNoTracking().Where(c => c.Id == customerId).Select(c => new { c.Id, c.Name, c.Type, c.Phone }).FirstOrDefaultAsync(cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var days = await db.ContractorTerms.AsNoTracking().Where(t => t.Id == customerId).Select(t => (int?)t.PaymentTermsDays).FirstOrDefaultAsync(cancellationToken) ?? 0;

        var projects = await db.ContractProjects.AsNoTracking()
            .Where(p => p.CustomerId == customerId && (projectId == null || p.Id == projectId))
            .Select(p => new { p.Id, p.No, p.Name, p.Site, p.Status, p.RetentionPercent, p.RetentionReleasedOn })
            .ToListAsync(cancellationToken);
        if (projectId is not null && projects.Count == 0)
        {
            return StatementErrors.ProjectMismatch;
        }

        var projectNo = projects.ToDictionary(p => p.Id, p => p.No);
        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.CustomerId == customerId && (projectId == null || o.ProjectId == projectId))
            .Select(o => new OrderFact(o.Id, o.No, o.Status, o.ProjectId, o.Phase, o.InvoiceNo, o.InvoicedAt, o.OrderDate, o.Total, o.Paid))
            .ToListAsync(cancellationToken);
        var orderIds = orders.ConvertAll(o => o.Id);
        var payments = await db.Set<OrderPayment>().AsNoTracking()
            .Where(p => orderIds.Contains(p.OrderId))
            .Select(p => new PaymentFact(p.OrderId, p.ReceiptNo, p.Amount, p.PaidOn))
            .ToListAsync(cancellationToken);
        var byId = orders.ToDictionary(o => o.Id);

        string? NoOf(Guid? id) => id is { } key && projectNo.TryGetValue(key, out var no) ? no : null;

        var events = new List<Event>();
        foreach (var o in orders.Where(o => o.InvoiceNo is not null && o.InvoicedAt is not null && o.Status != OrderStatus.Cancelled))
        {
            events.Add(new Event(KuwaitDays.DateOf(o.InvoicedAt!.Value), 0, StatementLineKind.Invoice, o.InvoiceNo!, o.No, NoOf(o.ProjectId), o.Phase, o.Total, 0m));
        }

        foreach (var p in payments)
        {
            var o = byId[p.OrderId];
            events.Add(new Event(p.PaidOn, 1, StatementLineKind.Payment, p.ReceiptNo, o.No, NoOf(o.ProjectId), o.Phase, 0m, p.Amount));
        }

        var opening = events.Where(e => e.Date < from).Sum(e => e.Debit - e.Credit);
        foreach (var released in projects.Where(p => p.RetentionReleasedOn is { } on && on >= from && on <= to))
        {
            events.Add(new Event(released.RetentionReleasedOn!.Value, 2, StatementLineKind.RetentionRelease, released.No, null, released.No, null, 0m, 0m));
        }

        var rows = new List<StatementLine>();
        var balance = opening;
        foreach (var e in events.Where(e => e.Date >= from && e.Date <= to).OrderBy(e => e.Date).ThenBy(e => e.Order).ThenBy(e => e.Ref, StringComparer.Ordinal))
        {
            balance += e.Debit - e.Credit;
            rows.Add(new StatementLine(e.Date, e.Kind, e.Ref, e.OrderNo, e.ProjectNo, e.Phase, e.Debit, e.Credit, balance));
        }

        var uninvoiced = orders
            .Where(o => o.InvoiceNo is null && o.Status != OrderStatus.Cancelled && o.OrderDate <= to)
            .OrderBy(o => o.OrderDate).ThenBy(o => o.No, StringComparer.Ordinal)
            .Select(o => new StatementPendingOrder(o.No, o.OrderDate, NoOf(o.ProjectId), o.Phase, o.Total, o.Paid))
            .ToList();

        // R23: the retention of the projects not yet released, on what was invoiced up to the end of the period.
        var held = 0m;
        foreach (var project in projects.Where(p => p.RetentionReleasedOn is null && p.RetentionPercent > 0))
        {
            var invoiced = orders
                .Where(o => o.ProjectId == project.Id && o.InvoiceNo is not null && o.InvoicedAt is not null && o.Status != OrderStatus.Cancelled && KuwaitDays.DateOf(o.InvoicedAt!.Value) <= to)
                .Sum(o => o.Total);
            held += ContractProject.RetentionOf(project.RetentionPercent, invoiced);
        }

        var summary = new StatementSummary(
            rows.Sum(r => r.Debit), rows.Sum(r => r.Credit), held, Math.Max(0m, balance - held), balance);
        var scoped = projectId is null ? null : projects.Select(p => new StatementProject(p.Id, p.No, p.Name, p.Site, p.Status, p.RetentionPercent)).Single();
        return new StatementResponse(
            new StatementCustomer(customer.Id, customer.Name, customer.Type, customer.Phone, days), scoped, from, to, opening, rows, uninvoiced, summary);
    }
}
