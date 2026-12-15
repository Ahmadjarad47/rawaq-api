namespace Rawaq.Api.Endpoints.Catalog.Media.Common;

/// <summary>R8: every live media id of the product, in the new order.</summary>
public sealed record ReorderProductMediaRequest(IReadOnlyList<Guid>? Ids);
