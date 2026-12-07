using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Production.Common;

namespace Rawaq.Application.Features.Operations.Production.Queries.GetProductionQueue;

/// <summary>R5: the orders on the floor by due date, run through the slowest station, with the estimated finish of each. Cached 60 seconds under <c>stations</c>, <c>orders</c> and <c>master-data</c>; the key has today.</summary>
public sealed record GetProductionQueueQuery : IQuery<ProductionQueueResponse>;
