namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// The filters of the quote list. <c>Status</c> is <c>new</c>, <c>contacted</c>, <c>converted</c>, <c>lost</c> or <c>all</c> (the default);
/// <c>Source</c> is <c>configurator</c>, <c>contact</c> or <c>survey</c>; <c>From</c> and <c>To</c> are Kuwait days of the creation (inclusive);
/// <c>Sort</c> is <c>newest</c> (the default), <c>total</c> (highest first) or <c>eta</c> (soonest first, none last).
/// </summary>
public sealed record QuoteFilter(string? Status, string? Source, string? Q, DateOnly? From, DateOnly? To, string? Sort)
{
    public static readonly IReadOnlyList<string> Statuses = ["new", "contacted", "converted", "lost", "all"];

    public static readonly IReadOnlyList<string> Sources = ["configurator", "contact", "survey"];

    public static readonly IReadOnlyList<string> SortFields = ["newest", "total", "eta"];
}
