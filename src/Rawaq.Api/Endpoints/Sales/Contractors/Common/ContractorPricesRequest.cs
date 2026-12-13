using Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorPrices;

namespace Rawaq.Api.Endpoints.Sales.Contractors.Common;

/// <summary>The whole fixed price list: <c>{productId, unitPrice}</c> lines, up to 500, no product twice.</summary>
public sealed record ContractorPricesRequest(IReadOnlyList<ContractorPriceInput>? Prices);
