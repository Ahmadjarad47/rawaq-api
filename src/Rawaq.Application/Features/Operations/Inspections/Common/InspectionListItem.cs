using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>An inspection in the history list (no results: the detail has them). <c>Version</c> is the ETag.</summary>
public sealed record InspectionListItem(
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
    uint Version);
