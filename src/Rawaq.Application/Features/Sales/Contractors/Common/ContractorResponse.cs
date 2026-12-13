namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>The price list of a customer: the terms (null until they are saved) and the fixed prices.</summary>
public sealed record ContractorResponse(ContractorTermsResponse? Terms, IReadOnlyList<ContractorPriceRow> Prices);
