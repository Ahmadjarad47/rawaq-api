using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Lookups.Commands.ReorderLookups;

internal sealed class ReorderLookupsCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<ReorderLookupsCommand>
{
    public async ValueTask<Result> Handle(ReorderLookupsCommand command, CancellationToken cancellationToken)
    {
        if (!LookupKinds.IsKnown(command.Kind))
        {
            return LookupErrors.KindInvalid;
        }

        var items = await db.Lookups.Where(l => l.Kind == command.Kind).OrderBy(l => l.SortOrder).ThenBy(l => l.Code).ToListAsync(cancellationToken);
        var byId = items.ToDictionary(l => l.Id);
        if (command.Ids.Distinct().Count() != command.Ids.Count || command.Ids.Any(id => !byId.ContainsKey(id)))
        {
            return LookupErrors.ReorderInvalid;
        }

        var listed = command.Ids.ToHashSet();
        var ordered = command.Ids.Select(id => byId[id]).Concat(items.Where(l => !listed.Contains(l.Id))).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SetOrder(i + 1);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
