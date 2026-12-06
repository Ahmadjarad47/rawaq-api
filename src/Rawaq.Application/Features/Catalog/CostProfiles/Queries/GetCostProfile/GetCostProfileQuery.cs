using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.CostProfiles.Common;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Queries.GetCostProfile;

/// <summary>The cost profile of one product (404 when it has none: the screen shows zeros).</summary>
public sealed record GetCostProfileQuery(Guid ProductId) : IQuery<CostProfileResponse>;
