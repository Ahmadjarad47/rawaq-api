using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Sales.Quotes.Common;

namespace Rawaq.Application.Features.Sales.Quotes.Queries.GetQuotes;

/// <summary>A page of quotes (spec 05 section 5). Cached (tag <c>quotes</c>, 5 minutes) unless the free-text filter <c>Q</c> (number, name, phone digits) is used.</summary>
public sealed record GetQuotesQuery(QuoteFilter Filter, int Page, int PageSize) : IQuery<PagedList<QuoteListItem>>;
