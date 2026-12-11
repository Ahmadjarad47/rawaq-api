namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>
/// The filters of the survey list. <c>Status</c> is <c>draft</c>, <c>submitted</c>, <c>converted</c>, <c>cancelled</c> or <c>all</c> (the default); <c>From</c> and <c>To</c> bound the visit date
/// (inclusive); <c>Q</c> searches the number, name, phone and address; <c>Sort</c> is <c>visit</c> (the latest visit first, the default) or <c>newest</c> (by creation).
/// </summary>
public sealed record SurveyFilter(string? Status, Guid? TeamId, Guid? CustomerId, DateOnly? From, DateOnly? To, string? Q, string? Sort)
{
    public static readonly IReadOnlyList<string> Statuses = ["draft", "submitted", "converted", "cancelled", "all"];

    public static readonly IReadOnlyList<string> SortFields = ["visit", "newest"];
}
