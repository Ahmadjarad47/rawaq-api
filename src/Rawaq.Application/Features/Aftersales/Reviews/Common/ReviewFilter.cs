namespace Rawaq.Application.Features.Aftersales.Reviews.Common;

/// <summary>
/// The filters of the review list (spec 25 section 5): the status (<c>pending</c>, <c>requested</c>, <c>submitted</c>, <c>approved</c>, <c>hidden</c> or <c>all</c>, the default), the stars, the installing team, the day of the
/// submission (<c>From</c> and <c>To</c>, inclusive) and a free text (the order number, the customer name, the display name, the comment).
/// </summary>
public sealed record ReviewFilter(string? Status, int? Rating, Guid? TeamId, DateOnly? From, DateOnly? To, string? Q)
{
    public static readonly IReadOnlyList<string> Statuses = ["pending", "requested", "submitted", "approved", "hidden", "all"];
}
