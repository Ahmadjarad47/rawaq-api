using Rawaq.Application.Abstractions.Search;

namespace Rawaq.Application.Features.Search.Global.Common;

/// <summary>One group of the response: its type, up to <c>limit</c> hits, best first, and whether there were more (R8).</summary>
public sealed record SearchGroup(string Type, bool More, IReadOnlyList<SearchHit> Hits);
