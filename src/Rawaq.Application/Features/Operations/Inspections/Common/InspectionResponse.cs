using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>One inspection with its results in the order they were recorded. <c>Version</c> is the ETag.</summary>
public sealed record InspectionResponse(
    Guid Id,
    Guid OrderId,
    string OrderNo,
    string CustomerName,
    DateOnly Date,
    string Inspector,
    InspectionOutcome Outcome,
    int DefectsCount,
    int StageBefore,
    int StageAfter,
    string? Notes,
    IReadOnlyList<InspectionResultResponse> Results,
    DateTimeOffset CreatedAt,
    uint Version);
