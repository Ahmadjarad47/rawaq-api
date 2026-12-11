using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.Settings.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.Settings.Commands.UpdateMessaging;

internal sealed class UpdateMessagingCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateMessagingCommand, SettingsResponse>
{
    public async ValueTask<Result<SettingsResponse>> Handle(UpdateMessagingCommand command, CancellationToken cancellationToken)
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

        if (settings.UpdateMessaging(command.Messaging) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return settings.ToResponse();
    }
}
