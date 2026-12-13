using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Application.Features.Files.Public.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Public.Commands.UploadDoorPhoto;

internal sealed class UploadDoorPhotoCommandHandler(IApplicationDbContext db, PublicPhotoUploader uploader) : ICommandHandler<UploadDoorPhotoCommand, PublicPhotoResponse>
{
    public async ValueTask<Result<PublicPhotoResponse>> Handle(UploadDoorPhotoCommand command, CancellationToken cancellationToken)
    {
        if (!PublicDoorToken.IsWellFormed(command.Token))
        {
            return DoorUnitErrors.NotFound;
        }

        var token = command.Token;
        var unitId = await db.DoorUnits.AsNoTracking().Where(u => u.PublicToken == token && u.Active).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
        if (unitId is null)
        {
            return DoorUnitErrors.NotFound;
        }

        var ticketId = await db.ServiceTickets.AsNoTracking()
            .Where(t => t.DoorUnitId == unitId && (t.Status == ServiceTicketStatus.Open || t.Status == ServiceTicketStatus.Scheduled))
            .Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
        if (ticketId is null)
        {
            return AttachmentErrors.NoOpenRequest;
        }

        return await uploader.UploadAsync(new AttachmentOwner(AttachmentOwnerType.ServiceTicket, ticketId.Value), command.FileName, command.Content, command.Length, cancellationToken);
    }
}
