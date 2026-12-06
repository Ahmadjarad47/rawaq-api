using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Boms.Common;

/// <summary>A row of the BOM list: the product, how many lines, the process minutes and the material cost (null when the cost is not available).</summary>
public sealed record BomSummary(
    Guid ProductId,
    string ProductName,
    int LineCount,
    ProcessMinutes ProcessMinutes,
    decimal ProcessTotal,
    decimal? MaterialCost,
    bool CostAvailable,
    uint Version);
