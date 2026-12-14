using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Commands.DeleteAttachment;

internal sealed class DeleteAttachmentCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, OwnerAccess access, IUserContext user, IClock clock)
    : ICommandHandler<DeleteAttachmentCommand>
{
    public async ValueTask<Result> Handle(DeleteAttachmentCommand command, CancellationToken cancellationToken)
    {
        var attachment = await db.Attachments.FirstOrDefaultAsync(a => a.Id == command.Id && a.DeletedAt == null, cancellationToken);
        if (attachment is null)
        {
            return AttachmentErrors.NotFound;
        }

        var action = attachment.Kind == AttachmentKind.Signature ? OwnerAction.DeleteSignature : OwnerAction.Write;
        if (!await access.AllowsAsync(attachment.OwnerType, action, cancellationToken))
        {
            return AttachmentErrors.Forbidden;
        }

        if (!attachment.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        attachment.Delete(clock.UtcNow, user.UserId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
