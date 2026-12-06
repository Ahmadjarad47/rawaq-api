using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Queries.GetLookupUsage;

/// <summary>Where each lookup of a kind is used: <c>{ code: [{source, n}] }</c> (an empty list for an unused one). Not cached.</summary>
public sealed record GetLookupUsageQuery(string Kind) : IQuery<IReadOnlyDictionary<string, IReadOnlyList<UsageEntry>>>;
