using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Usage;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.DeleteLookup;

internal sealed class DeleteLookupCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IEnumerable<IUsageCounter<LookupRef>> counters) : ICommandHandler<DeleteLookupCommand>
{
    public async ValueTask<Result> Handle(DeleteLookupCommand command, CancellationToken cancellationToken)
    {
        var lookup = await db.Lookups.FirstOrDefaultAsync(l => l.Id == command.Id, cancellationToken);
        if (lookup is null)
        {
            return LookupErrors.NotFound;
        }

        if (!lookup.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var usage = await UsageCollector.CollectAsync(counters, new LookupRef(lookup.Kind, lookup.Code), cancellationToken);
        if (usage.Count > 0)
        {
            return LookupErrors.InUse(usage);
        }

        if (await db.EnsureNotLastActiveAsync(locks, lookup, cancellationToken) is { IsFailure: true } last)
        {
            return last.Error;
        }

        db.Lookups.Remove(lookup);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
