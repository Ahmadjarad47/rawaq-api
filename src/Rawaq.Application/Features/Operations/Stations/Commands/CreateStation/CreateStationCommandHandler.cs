using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Stations.Commands.CreateStation;

internal sealed class CreateStationCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<CreateStationCommand, StationResponse>
{
    public async ValueTask<Result<StationResponse>> Handle(CreateStationCommand command, CancellationToken cancellationToken)
    {
        var next = (await db.Stations.MaxAsync(s => (int?)s.SortOrder, cancellationToken) ?? 0) + 1;
        var created = Station.Create(new StationDraft(command.Name, command.NameEn, command.Kind, command.DoorsPerDay, command.Active ?? true, command.SortOrder), next);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Stations.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return StationResponse.From(created.Value);
    }
}
