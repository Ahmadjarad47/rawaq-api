using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetJobs;

/// <summary>
/// The jobs of a period, by date then window. The period is <c>Week</c> (any day: its Sunday to Saturday week) or <c>From</c> and <c>To</c> (both, at most 62 days), and the current week (Kuwait) when none is
/// given. <c>TeamId</c>, <c>Status</c> (<c>planned</c>, <c>on-the-way</c>, <c>done</c>, <c>failed</c>) and <c>OrderId</c> narrow it. Cached 5 minutes under <c>jobs</c>, <c>orders</c> and <c>customers</c> (the
/// order number and the customer name are in the row); the key has the resolved period.
/// </summary>
public sealed record GetJobsQuery(DateOnly? Week, DateOnly? From, DateOnly? To, Guid? TeamId, string? Status, Guid? OrderId) : IQuery<IReadOnlyList<JobResponse>>
{
    public const int MaxDays = 62;

    public static readonly IReadOnlyList<string> Statuses = ["planned", "on-the-way", "done", "failed"];
}
