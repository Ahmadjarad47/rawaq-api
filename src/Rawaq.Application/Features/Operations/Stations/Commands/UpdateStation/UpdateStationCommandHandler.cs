using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Stations.Commands.UpdateStation;

internal sealed class UpdateStationCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<UpdateStationCommand, StationResponse>
{
    public async ValueTask<Result<StationResponse>> Handle(UpdateStationCommand command, CancellationToken cancellationToken)
    {
        var station = await db.Stations.FirstOrDefaultAsync(s => s.Id == command.Id, cancellationToken);
        if (station is null)
        {
            return StationErrors.NotFound;
        }

        if (!station.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (station.Update(new StationDraft(command.Name, command.NameEn, command.Kind, command.DoorsPerDay, command.Active ?? station.Active, command.SortOrder)) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return StationResponse.From(station);
    }
}
