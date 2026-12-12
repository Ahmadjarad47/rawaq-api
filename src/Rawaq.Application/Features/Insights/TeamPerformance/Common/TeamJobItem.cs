using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>
/// A job of the period (done in it, or first put on in it). <c>OnTime</c> is set for a done job only. The rating and the tickets are per team (see the team row), not per job.
/// </summary>
public sealed record TeamJobItem(
    Guid JobId,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    Guid TeamId,
    string TeamName,
    TeamKind Kind,
    DateOnly FirstJobDate,
    DateOnly JobDate,
    DateTimeOffset? CompletedAt,
    JobStatus Status,
    bool? OnTime,
    int RescheduleCount,
    int FailCount);
