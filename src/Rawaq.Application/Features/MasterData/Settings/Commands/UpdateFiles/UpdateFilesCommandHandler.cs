using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateFiles;

internal sealed class UpdateFilesCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateFilesCommand, SettingsResponse>
{
    public async ValueTask<Result<SettingsResponse>> Handle(UpdateFilesCommand command, CancellationToken cancellationToken)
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

        if (settings.UpdateFiles(command.Files) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return settings.ToResponse();
    }
}
