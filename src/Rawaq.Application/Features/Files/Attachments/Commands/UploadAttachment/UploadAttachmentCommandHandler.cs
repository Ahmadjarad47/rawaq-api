using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Commands.UploadAttachment;

internal sealed class UploadAttachmentCommandHandler(IApplicationDbContext db, IAttachments attachments, OwnerAccess access)
    : ICommandHandler<UploadAttachmentCommand, AttachmentResponse>
{
    public async ValueTask<Result<AttachmentResponse>> Handle(UploadAttachmentCommand command, CancellationToken cancellationToken)
    {
        var failed = new List<string>();
        if (command.OwnerType is null)
        {
            failed.Add("ownerType");
        }

        if (command.OwnerId == Guid.Empty)
        {
            failed.Add("ownerId");
        }

        if (command.Kind is not (AttachmentKind.Photo or AttachmentKind.Document))
        {
            failed.Add("kind");
        }

        if (command.Content is null)
        {
            failed.Add("file");
        }

        if (failed.Count > 0)
        {
            return AttachmentErrors.Invalid(failed);
        }

        var type = command.OwnerType!.Value;
        if (!await access.AllowsAsync(type, OwnerAction.Write, cancellationToken))
        {
            return AttachmentErrors.Forbidden;
        }

        var attached = await attachments.AttachAsync(
            new AttachmentUpload(new AttachmentOwner(type, command.OwnerId), command.Kind!.Value, AttachmentSource.Staff, command.FileName, command.Caption, command.Content!, command.Length),
            cancellationToken);
        if (attached.IsFailure)
        {
            return attached.Error;
        }

        return await AttachmentReader.LoadAsync(db, attached.Value.Id, cancellationToken) ?? throw new InvalidOperationException("The attachment that was just saved is missing.");
    }
}
