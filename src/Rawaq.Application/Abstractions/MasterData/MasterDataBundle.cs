namespace Rawaq.Application.Abstractions.MasterData;

/// <summary>
/// Everything the site and the admin read at start-up (<c>GET /public/master-data</c>): every lookup of the nine kinds (active or not, because
/// old records need their labels) keyed by the kebab-case kind, the settings, and the active public-site projects.
/// </summary>
public sealed record MasterDataBundle(
    IReadOnlyDictionary<string, IReadOnlyList<LookupEntry>> Lookups,
    MasterDataSettings Settings,
    IReadOnlyList<ProjectEntry> Projects);
