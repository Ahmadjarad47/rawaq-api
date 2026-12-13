using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Commands.UpdateDoorUnit;

internal sealed class UpdateDoorUnitCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IPublicSiteLinks links, IClock clock)
    : ICommandHandler<UpdateDoorUnitCommand, DoorUnitResponse>
{
    public async ValueTask<Result<DoorUnitResponse>> Handle(UpdateDoorUnitCommand command, CancellationToken cancellationToken)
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

        if (command.InstalledOn is not { } installedOn || command.WarrantyMonths is not { } months)
        {
            // A missing field is a failed rule (the request shape), not a different error.
            return DoorUnitErrors.Invalid([.. new[] { command.InstalledOn is null ? "installedOn" : null, command.WarrantyMonths is null ? "warrantyMonths" : null }.OfType<string>()]);
        }

        if (unit.Correct(installedOn, months, command.NextMaintenanceOn, clock.Today) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DoorUnitReader.LoadAsync(db, links, clock, unit.Id, cancellationToken) ?? throw new InvalidOperationException("The door unit that was just saved is missing.");
    }
}
