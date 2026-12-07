using Rawaq.Application.Features.Operations.Common;

namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>What recording an inspection answers: the inspection and the order as it stands after the stage change.</summary>
public sealed record RecordInspectionResponse(InspectionResponse Inspection, OrderStateResponse Order);
