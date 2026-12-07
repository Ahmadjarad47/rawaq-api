using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Stations.Commands.DeleteStation;

internal sealed class DeleteStationCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteStationCommand>
{
    public async ValueTask<Result> Handle(DeleteStationCommand command, CancellationToken cancellationToken)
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

        db.Stations.Remove(station);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
