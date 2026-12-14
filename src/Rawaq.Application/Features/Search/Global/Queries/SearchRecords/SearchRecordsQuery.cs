using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Search.Global.Common;

namespace Rawaq.Application.Features.Search.Global.Queries.SearchRecords;

/// <summary>
/// The global search (spec 14 section 5): <paramref name="Q"/> (2..100 characters), up to <paramref name="Limit"/> hits per group (1..10, default 5),
/// optionally only the groups named in <paramref name="Types"/> (comma separated). Only the groups the caller may view run.
/// </summary>
public sealed record SearchRecordsQuery(string? Q, int? Limit, string? Types) : IQuery<SearchResult>;
