using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Common;

/// <summary>The order after an inspection or a job moved it: its stage, status and new version (so the front end updates its copy without reading the order again).</summary>
public sealed record OrderStateResponse(Guid Id, int Stage, OrderStatus Status, uint Version);
