using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateProduction;

internal sealed class UpdateProductionCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateProductionCommand, SettingsResponse>
{
    public async ValueTask<Result<SettingsResponse>> Handle(UpdateProductionCommand command, CancellationToken cancellationToken)
    {
        var settings = await db.AppSettings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        if (!settings.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (settings.UpdateProduction(command.Production) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return settings.ToResponse();
    }
}
