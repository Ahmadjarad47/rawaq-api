namespace Rawaq.Application.Features.Search.Global.Common;

/// <summary>The response of <c>GET /search</c> (spec 14 section 5): the trimmed text and the non-empty groups the caller may view, in the R9 order.</summary>
public sealed record SearchResult(string Q, IReadOnlyList<SearchGroup> Groups);
