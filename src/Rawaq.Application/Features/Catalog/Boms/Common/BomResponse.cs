using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Boms.Common;

/// <summary>
/// A product bill of materials with its costs. <c>costAvailable</c> is false until the inventory part exists: the item names, units and costs are
/// then null and so is <c>materialCost</c>.
/// </summary>
public sealed record BomResponse(
    Guid ProductId,
    IReadOnlyList<BomLineResponse> Lines,
    ProcessMinutes ProcessMinutes,
    decimal ProcessTotal,
    decimal? MaterialCost,
    bool CostAvailable,
    uint Version);
