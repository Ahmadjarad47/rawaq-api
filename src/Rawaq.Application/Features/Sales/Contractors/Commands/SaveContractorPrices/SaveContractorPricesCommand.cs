using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Contractors.Common;

namespace Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorPrices;

/// <summary>
/// Spec 20 R20: replaces the whole fixed price list of a contractor (If-Match with the version of the terms; 428 without, 412 when stale). Up to 500 lines, no product twice, each price above
/// zero. A customer with no terms yet gets default terms in the same save (no version needed). Existing orders and quotes keep their prices (R17).
/// </summary>
public sealed record SaveContractorPricesCommand(Guid CustomerId, IReadOnlyList<ContractorPriceInput>? Prices, uint? ExpectedVersion)
    : ICommand<ContractorResponse>, ITransactionalCommand;
