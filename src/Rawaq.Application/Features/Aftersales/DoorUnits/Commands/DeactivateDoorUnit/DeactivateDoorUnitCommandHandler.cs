using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.DeactivateDoorUnit;

internal sealed class DeactivateDoorUnitCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IPublicSiteLinks links, IClock clock, IAuditTrail audit)
    : ICommandHandler<DeactivateDoorUnitCommand, DoorUnitResponse>
{
    public async ValueTask<Result<DoorUnitResponse>> Handle(DeactivateDoorUnitCommand command, CancellationToken cancellationToken)
    {
        // The same lock as a new ticket on this door, so a request that arrives at the same moment is either seen here or sees the door inactive.
        await locks.AcquireAsync("service-door:" + command.Id, cancellationToken);
        var unit = await db.DoorUnits.FirstOrDefaultAsync(u => u.Id == command.Id, cancellationToken);
        if (unit is null)
        {
            return DoorUnitErrors.NotFound;
        }

        if (!unit.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var unitId = unit.Id;
        if (unit.Active && await db.ServiceTickets.AnyAsync(t => t.DoorUnitId == unitId && (t.Status == ServiceTicketStatus.Open || t.Status == ServiceTicketStatus.Scheduled), cancellationToken))
        {
            return DoorUnitErrors.HasLiveTicket;
        }

        if (unit.Deactivate(command.Reason, clock.UtcNow) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        audit.Data("deactivate", "door_units", unit.Id, unit.Code);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DoorUnitReader.LoadAsync(db, links, clock, unit.Id, cancellationToken) ?? throw new InvalidOperationException("The door unit that was just saved is missing.");
    }
}
