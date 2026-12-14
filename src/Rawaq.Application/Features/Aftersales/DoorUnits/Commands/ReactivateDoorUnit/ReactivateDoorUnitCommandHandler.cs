using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.ReactivateDoorUnit;

internal sealed class ReactivateDoorUnitCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IPublicSiteLinks links, IClock clock, IAuditTrail audit)
    : ICommandHandler<ReactivateDoorUnitCommand, DoorUnitResponse>
{
    public async ValueTask<Result<DoorUnitResponse>> Handle(ReactivateDoorUnitCommand command, CancellationToken cancellationToken)
    {
        var unit = await db.DoorUnits.FirstOrDefaultAsync(u => u.Id == command.Id, cancellationToken);
        if (unit is null)
        {
            return DoorUnitErrors.NotFound;
        }

        if (!unit.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (unit.Reactivate() is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        audit.Data("reactivate", "door_units", unit.Id, unit.Code);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DoorUnitReader.LoadAsync(db, links, clock, unit.Id, cancellationToken) ?? throw new InvalidOperationException("The door unit that was just saved is missing.");
    }
}
