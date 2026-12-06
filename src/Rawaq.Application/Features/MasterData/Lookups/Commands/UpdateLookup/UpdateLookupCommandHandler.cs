using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.UpdateLookup;

internal sealed class UpdateLookupCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks)
    : ICommandHandler<UpdateLookupCommand, LookupResponse>
{
    public async ValueTask<Result<LookupResponse>> Handle(UpdateLookupCommand command, CancellationToken cancellationToken)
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

        var draft = command.Draft;
        if (draft.Kind != lookup.Kind || (draft.Code is not null && draft.Code.Trim() != lookup.Code))
        {
            return LookupErrors.CodeImmutable;
        }

        if (Lookup.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureReferencesAsync(draft, cancellationToken) is { IsFailure: true } missing)
        {
            return missing.Error;
        }

        if (!draft.Active && await db.EnsureNotLastActiveAsync(locks, lookup, cancellationToken) is { IsFailure: true } last)
        {
            return last.Error;
        }

        if (lookup.Update(draft) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return lookup.ToResponse();
    }
}
