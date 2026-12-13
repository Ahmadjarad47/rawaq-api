using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common;
using Rawaq.Application.Features.Sales.Contractors.Common;

namespace Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorTerms;

/// <summary>
/// Spec 20 R19: saves the terms of a contractor (upsert). No terms yet: they are created (no version needed, 201). Terms exist: they need their version (If-Match; 428 without,
/// 412 when stale) and are replaced as a whole.
/// </summary>
public sealed record SaveContractorTermsCommand(
    Guid CustomerId, decimal? DiscountPercent, decimal? DefaultRetentionPercent, int? PaymentTermsDays, string? Notes, uint? ExpectedVersion)
    : ICommand<Upserted<ContractorTermsResponse>>, ITransactionalCommand;
