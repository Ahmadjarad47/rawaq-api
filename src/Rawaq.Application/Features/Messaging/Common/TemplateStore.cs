using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>The templates, cached (tag <c>message-templates</c>) because every message that is queued reads one (spec 18 cache section).</summary>
internal sealed class TemplateStore(IApplicationDbContext db, ICacheService cache)
{
    public async Task<IReadOnlyList<TemplateSnapshot>> AllAsync(CancellationToken cancellationToken) =>
        await cache.GetOrSetAsync<List<TemplateSnapshot>>(
            CacheKeys.For("messaging", "templates"),
            async token => [.. (await db.MessageTemplates.AsNoTracking().OrderBy(t => t.OwnerPart).ThenBy(t => t.Code).ToListAsync(token)).Select(TemplateSnapshot.From)],
            ["message-templates"],
            TimeSpan.FromMinutes(10),
            cancellationToken);

    public async Task<TemplateSnapshot?> FindAsync(string code, CancellationToken cancellationToken) =>
        (await AllAsync(cancellationToken)).FirstOrDefault(t => t.Code == code);
}
