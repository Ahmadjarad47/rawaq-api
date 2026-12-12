using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Common;

/// <summary>A delivery or installation job with the number of its order and the customer. <c>Window</c> is <c>am</c> or <c>pm</c>, <c>Status</c> is kebab-case (<c>on-the-way</c>). <c>Version</c> is the ETag.</summary>
public sealed record JobResponse(
    Guid Id,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    TeamKind Kind,
    Guid TeamId,
    DateOnly Date,
    JobWindow Window,
    JobStatus Status,
    string Address,
    string? Notes,
    DateTimeOffset? CompletedAt,
    DateOnly FirstJobDate,
    int RescheduleCount,
    int FailCount,
    uint Version);
