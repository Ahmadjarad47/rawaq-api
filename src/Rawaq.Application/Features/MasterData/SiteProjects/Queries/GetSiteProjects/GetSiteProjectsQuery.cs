using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.SiteProjects.Common;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Queries.GetSiteProjects;

/// <summary>The public-site projects (all, or only active ones), in display order. Cached (tag <c>site-projects</c>).</summary>
public sealed record GetSiteProjectsQuery(bool? Active) : ICachedQuery<IReadOnlyList<SiteProjectResponse>>
{
    public string CacheKey => CacheKeys.For("site-projects", "list", ("active", Active));

    public IReadOnlyCollection<string> Tags => ["site-projects"];

    public TimeSpan? Duration => null;
}
