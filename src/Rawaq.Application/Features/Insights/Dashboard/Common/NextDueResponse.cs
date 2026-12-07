namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>The order the 3D viewer shows: the active order before delivery with the nearest upcoming due date (else the most recently late one).</summary>
public sealed record NextDueResponse(Guid OrderId, string OrderNo);
