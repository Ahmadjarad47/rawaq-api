using Rawaq.Application.Features.Operations.Inspections.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Operations.Inspections.Common;

/// <summary>
/// The body that records an inspection: the order, the date (today by default, never later), the inspector (free text), the outcome (<c>pass</c>, <c>rework</c>, <c>reject</c>; suggested from the failed checks when missing),
/// notes and the results (<c>itemCode</c> of a check item, <c>pass</c>, <c>note</c>). The defects count is the server's, a client cannot send it.
/// </summary>
public sealed record InspectionRequest(Guid? OrderId, DateOnly? Date, string? Inspector, InspectionOutcome? Outcome, string? Notes, IReadOnlyList<InspectionResultInput>? Results);
