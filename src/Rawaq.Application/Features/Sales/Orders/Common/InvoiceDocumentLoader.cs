using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>
/// Reads what the invoice and the receipt print (spec 13 section 6): the order as the API shows it, the company and contact details of the settings and the colour
/// names of the lines. The renderer gets plain values and decides nothing.
/// </summary>
internal static class InvoiceDocumentLoader
{
    public static async Task<Result<InvoiceDocument>> InvoiceAsync(
        IApplicationDbContext db, Guid orderId, DocumentLanguage language, DateOnly today, CancellationToken cancellationToken)
    {
        var order = await OrderReader.LoadAsync(db, orderId, today, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var colors = await ColorNamesAsync(db, order, language, cancellationToken);
        var arabic = language == DocumentLanguage.Ar;
        var lines = order.Items.Select(i => new InvoiceLine(
            i.LineNo,
            arabic ? i.ProductName : i.ProductNameEn,
            i.Color is { } c ? colors.GetValueOrDefault(c, c) : null,
            i.Width,
            i.Height,
            i.Qty,
            i.UnitPrice,
            i.LineTotal)).ToList();
        var payments = order.Payments.Select(p => new InvoicePayment(p.PaidOn, p.Method, p.ReceiptNo, p.Amount)).ToList();

        var kind = order.InvoiceNo is null ? InvoiceKind.Proforma : order.Status == OrderStatus.Cancelled ? InvoiceKind.Cancelled : InvoiceKind.Issued;
        var issueDate = order.InvoicedAt is { } at ? KuwaitDays.DateOf(at) : today;
        return new InvoiceDocument(
            language, kind, order.InvoiceNo, issueDate, order.DueDate, order.No, order.OrderDate, order.CustomerName, order.CustomerPhone, order.Site,
            order.Stage, order.DoorCount, lines, payments, order.Total, order.Paid, settings.Company, settings.Contact);
    }

    public static async Task<Result<ReceiptDocument>> ReceiptAsync(
        IApplicationDbContext db, Guid orderId, Guid paymentId, DocumentLanguage language, DateOnly today, CancellationToken cancellationToken)
    {
        var order = await OrderReader.LoadAsync(db, orderId, today, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        var index = order.Payments.ToList().FindIndex(p => p.Id == paymentId);
        if (index < 0)
        {
            return OrderErrors.PaymentNotFound;
        }

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var payment = order.Payments[index];

        // The balance once this payment (and the ones before it) is counted: the payments come oldest first.
        var remaining = Math.Max(0m, order.Total - order.Payments.Take(index + 1).Sum(p => p.Amount));
        return new ReceiptDocument(language, payment.ReceiptNo, payment.PaidOn, order.CustomerName, payment.Amount, payment.Method, order.No, order.InvoiceNo, remaining, settings.Company);
    }

    private static async Task<Dictionary<string, string>> ColorNamesAsync(IApplicationDbContext db, OrderResponse order, DocumentLanguage language, CancellationToken cancellationToken)
    {
        var codes = order.Items.Select(i => i.Color).Where(c => c is not null).Select(c => c!).Distinct().ToList();
        if (codes.Count == 0)
        {
            return [];
        }

        var rows = await db.Lookups.AsNoTracking()
            .Where(l => l.Kind == LookupKinds.DoorColor && codes.Contains(l.Code))
            .Select(l => new { l.Code, l.NameAr, l.NameEn })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Code, r => language == DocumentLanguage.Ar ? r.NameAr : r.NameEn);
    }
}
