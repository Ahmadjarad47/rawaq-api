using Rawaq.Domain.Catalog;

namespace Rawaq.Api.Endpoints.Catalog.Boms.SaveBom;

/// <summary>
/// <c>lines</c>: <c>{itemId, qtyPerDoor, wastePct}</c> (at most 100, no item twice); <c>processMinutes</c>: <c>{cutting, assembly, finishing, packing}</c>
/// (0 to 9999 minutes per door).
/// </summary>
public sealed record SaveBomRequest(IReadOnlyList<BomLineDraft>? Lines, ProcessMinutes? ProcessMinutes);
