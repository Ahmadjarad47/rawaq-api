using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

internal static class QuoteMapping
{
    /// <summary>Needs the lines and their accessories loaded.</summary>
    public static QuoteResponse ToResponse(this Quote q, DateOnly today, QuoteOrderRef? order = null, QuoteSurveyRef? survey = null, IReadOnlyList<QuoteMessageRef>? messages = null) => new(
        q.Id,
        q.No,
        q.CustomerName,
        q.Phone,
        q.Email,
        q.City,
        q.Notes,
        q.Source,
        q.Status,
        q.Eta,
        q.Total,
        q.DoorCount,
        q.OrderId,
        order,
        survey,
        q.StatusChangedAt,
        q.CreatedAt,
        q.UpdatedAt,
        [.. q.Lines.OrderBy(l => l.LineNo).Select(l => new QuoteLineResponse(
            l.LineNo,
            l.ProductId,
            l.ProductName,
            l.ProductNameEn,
            l.DoorType,
            l.Family,
            l.Color,
            l.Width,
            l.Height,
            l.Qty,
            l.UnitPrice,
            l.AccessoriesPerDoor,
            l.LineTotal,
            [.. l.Accessories.OrderBy(a => a.Code, StringComparer.Ordinal).Select(a => new QuoteAccessoryResponse(a.Code, a.Name, a.NameEn, a.Price))]))],
        q.ValidUntil,
        q.FollowUpAt,
        q.LastContactAt,
        q.IsExpired(today),
        q.LostReason,
        q.LostNote,
        q.RemindersSent,
        messages ?? [],
        q.Version);

    /// <summary>The numbers the public site gets back (needs the lines and their accessories).</summary>
    public static PublicQuoteResponse ToPublicResponse(this Quote q) => new(
        q.Id,
        q.No,
        q.Status,
        q.Source,
        q.Total,
        q.Eta,
        q.CreatedAt,
        [.. q.Lines.OrderBy(l => l.LineNo).Select(l => new PublicQuoteLineResponse(
            l.ProductId,
            l.ProductName,
            l.ProductNameEn,
            l.DoorType,
            l.Family,
            l.Color,
            l.Width,
            l.Height,
            l.Qty,
            l.UnitPrice,
            [.. l.Accessories.OrderBy(a => a.Code, StringComparer.Ordinal).Select(a => new PublicQuoteAccessoryResponse(a.Code, a.Price))],
            l.LineTotal))],
        q.TrackingToken);
}
