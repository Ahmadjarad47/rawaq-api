using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>Builds the full quote response (order, survey and the messages sent about it) for the detail and for the follow-up commands (spec 22 section 5).</summary>
internal static class QuoteResponses
{
    public const string MessageSubject = "quote";

    /// <summary>The automatic "we received it" messages carry the area name instead (part 27); the detail shows both, or it says nothing was sent when something was.</summary>
    private const string AutomaticSubject = "quotes";

    /// <summary>Needs the lines and their accessories loaded.</summary>
    public static async Task<QuoteResponse> BuildAsync(IApplicationDbContext db, Quote quote, DateOnly today, CancellationToken cancellationToken)
    {
        var order = quote.OrderId is { } orderId
            ? await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new QuoteOrderRef(o.Id, o.No)).FirstOrDefaultAsync(cancellationToken)
            : null;
        var survey = quote.SurveyId is { } surveyId
            ? await db.Surveys.AsNoTracking().Where(s => s.Id == surveyId).Select(s => new QuoteSurveyRef(s.Id, s.No)).FirstOrDefaultAsync(cancellationToken)
            : null;
        var messages = await db.OutboundMessages.AsNoTracking()
            .Where(m => (m.SubjectType == MessageSubject || m.SubjectType == AutomaticSubject) && m.SubjectId == quote.Id)
            .OrderByDescending(m => m.QueuedAt)
            .Select(m => new QuoteMessageRef(m.Id, m.Status, m.Channel, m.QueuedAt, m.SentAt))
            .ToListAsync(cancellationToken);
        return quote.ToResponse(today, order, survey, messages);
    }
}
