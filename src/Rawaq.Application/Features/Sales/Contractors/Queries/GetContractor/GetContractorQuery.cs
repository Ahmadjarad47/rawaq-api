using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Contractors.Common;

namespace Rawaq.Application.Features.Sales.Contractors.Queries.GetContractor;

/// <summary>The contractor terms and fixed prices of a customer (spec 20 section 5). Cached 5 minutes under the tag <c>contractor-pricing:{customerId}</c> and <c>products</c>.</summary>
public sealed record GetContractorQuery(Guid CustomerId) : IQuery<ContractorResponse>;
