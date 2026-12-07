using Rawaq.Domain.Catalog;

namespace Rawaq.Api.Endpoints.Catalog.Boms.SaveBom;

/// <summary>
/// <c>lines</c>: <c>{itemId, qtyPerDoor, wastePct, color?, scalesWithArea?}</c> (at most 100, no (item, colour) pair twice; <c>color</c> is one of the product colours, else 422 Bom.UnknownColor); <c>processMinutes</c>: <c>{cutting, assembly, finishing, packing}</c>
/// (0 to 9999 minutes per door).
/// </summary>
public sealed record SaveBomRequest(IReadOnlyList<BomLineDraft>? Lines, ProcessMinutes? ProcessMinutes);
