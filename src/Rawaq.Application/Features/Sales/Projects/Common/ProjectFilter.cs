namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>The filters of the project list (spec 20 section 5): <c>Status</c> is <c>active</c>, <c>handed-over</c>, <c>closed</c> or <c>all</c> (the default); <c>Sort</c> is <c>newest</c> (the default), <c>name</c> or <c>due</c> (the soonest expected handover first).</summary>
public sealed record ProjectFilter(Guid? CustomerId, string? Status, string? Q, string? Sort)
{
    public static readonly IReadOnlyList<string> Statuses = ["all", "active", "handed-over", "closed"];

    public static readonly IReadOnlyList<string> SortFields = ["newest", "name", "due"];
}
