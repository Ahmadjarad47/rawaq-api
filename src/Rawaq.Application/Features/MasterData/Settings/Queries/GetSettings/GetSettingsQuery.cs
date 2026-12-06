using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;

namespace Rawaq.Application.Features.MasterData.Settings.Queries.GetSettings;

/// <summary>The settings document (cached, tag <c>settings</c>).</summary>
public sealed record GetSettingsQuery : ICachedQuery<SettingsResponse>
{
    public string CacheKey => "settings:detail";

    public IReadOnlyCollection<string> Tags => ["settings"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
