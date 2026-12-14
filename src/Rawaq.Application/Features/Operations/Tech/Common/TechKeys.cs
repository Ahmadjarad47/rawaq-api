using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>
/// Spec 17 R6, the idempotency keys of the technician writes. Inside the write's transaction: <see cref="CheckAsync"/> locks the key (two copies of one request cannot both pass), answers the earlier
/// request when the key was used for the same user, operation and target (a replay), <c>Tech.KeyReused</c> when it was used for something else, and null for a new key; <see cref="Record"/> adds the key
/// next to the write so both are committed together (a failed write leaves no key).
/// </summary>
internal sealed class TechKeys(IApplicationDbContext db, IDbLocks locks, IClock clock)
{
    public async Task<Result<TechRequest?>> CheckAsync(Guid? key, Guid userId, string operation, Guid targetId, CancellationToken cancellationToken)
    {
        if (key is not { } k)
        {
            return (TechRequest?)null;
        }

        await locks.AcquireAsync("tech-key:" + k, cancellationToken);
        var earlier = await db.TechRequests.FindAsync([k], cancellationToken);
        if (earlier is null)
        {
            return (TechRequest?)null;
        }

        return earlier.Matches(userId, operation, targetId) ? earlier : TechErrors.KeyReused;
    }

    public void Record(Guid? key, Guid userId, string operation, Guid targetId, Guid? resultId = null)
    {
        if (key is { } k)
        {
            db.TechRequests.Add(new TechRequest(k, userId, operation, targetId, resultId, clock.UtcNow));
        }
    }
}
