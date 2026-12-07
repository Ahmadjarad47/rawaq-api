using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Sales;

/// <summary>
/// Part 05 topics and tags (spec 05 section 5.1): a quote gives <c>quotes</c> and <c>quotes:{id}</c> (the SSE topic needs <c>quotes.view</c>).
/// The lines never change after creation, so only the root is mapped. Part 06 adds the order entities here.
/// </summary>
public sealed class SalesChangeMap : ChangeMap
{
    public SalesChangeMap() => Map<Quote>("quotes", e => e.Id);
}
