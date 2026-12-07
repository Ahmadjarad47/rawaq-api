using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Production.Common;

namespace Rawaq.Application.Features.Operations.Production.Queries.GetProductionLoad;

/// <summary>
/// R1 to R4: the load of every station over the next <c>Days</c> working days (1 to 60, 14 by default) from <c>From</c> (today in Kuwait by default). Cached 60 seconds under <c>stations</c>, <c>orders</c> and
/// <c>master-data</c>; the key has today because the plan starts from it.
/// </summary>
public sealed record GetProductionLoadQuery(DateOnly? From, int? Days) : IQuery<ProductionLoadResponse>
{
    public const int DefaultDays = 14;
    public const int MaxDays = 60;
}
