using Rawaq.Application.Features.Sales.Contractors.Common;

namespace Rawaq.Api.Endpoints.Sales.Contractors.Common;

/// <summary>The lines to price: <c>{productId, width, height, qty, accessoryIds?}</c>, 1 to 100.</summary>
public sealed record PriceCheckRequest(IReadOnlyList<PriceCheckLineInput>? Lines);
