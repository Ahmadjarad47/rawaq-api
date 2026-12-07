using Rawaq.Domain.Catalog;

namespace Rawaq.Application.Features.Catalog.Boms.Common;

/// <summary>
/// A row of the BOM list: the product, how many lines, the process minutes and the material cost. <c>Lines</c> is filled only for <c>?include=lines</c> (the same line shape as the single BOM, so one request
/// gives the SPA every BOM with its costs); otherwise it is null.
/// </summary>
public sealed record BomSummary(
    Guid ProductId,
    string ProductName,
    int LineCount,
    ProcessMinutes ProcessMinutes,
    decimal ProcessTotal,
    decimal? MaterialCost,
    bool CostAvailable,
    uint Version,
    IReadOnlyList<BomLineResponse>? Lines = null);
