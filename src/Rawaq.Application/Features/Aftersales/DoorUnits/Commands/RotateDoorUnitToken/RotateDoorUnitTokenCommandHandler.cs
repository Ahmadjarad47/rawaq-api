using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.RotateDoorUnitToken;

internal sealed class RotateDoorUnitTokenCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IPublicSiteLinks links, IAuditTrail audit)
    : ICommandHandler<RotateDoorUnitTokenCommand, RotatedDoorToken>
{
    public async ValueTask<Result<RotatedDoorToken>> Handle(RotateDoorUnitTokenCommand command, CancellationToken cancellationToken)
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

        unit.RotateToken();
        audit.Data("rotate-token", "door_units", unit.Id, unit.Code);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var version = await db.DoorUnits.AsNoTracking().Where(u => u.Id == unit.Id).Select(u => u.Version).FirstAsync(cancellationToken);
        return new RotatedDoorToken(links.Door(unit.PublicToken), version);
    }
}
