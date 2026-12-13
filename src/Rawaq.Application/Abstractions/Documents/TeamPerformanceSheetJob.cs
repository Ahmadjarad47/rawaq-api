using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>One job of the second sheet of the team performance workbook. <c>OnTime</c> is set for a done job only.</summary>
public sealed record TeamPerformanceSheetJob(
    string OrderNo,
    string CustomerName,
    string TeamName,
    DateOnly FirstJobDate,
    DateOnly JobDate,
    DateTimeOffset? CompletedAt,
    JobStatus Status,
    bool? OnTime,
    int RescheduleCount,
    int FailCount);
