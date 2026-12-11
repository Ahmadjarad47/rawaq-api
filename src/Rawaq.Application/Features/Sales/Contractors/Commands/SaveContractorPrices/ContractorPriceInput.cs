namespace Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorPrices;

/// <summary>One fixed price of the list: the product and its price at the default size (up to three decimals).</summary>
public sealed record ContractorPriceInput(Guid ProductId, decimal UnitPrice);
