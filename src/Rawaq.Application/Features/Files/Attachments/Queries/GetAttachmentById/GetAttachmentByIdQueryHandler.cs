using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentById;

internal sealed class GetAttachmentByIdQueryHandler(IApplicationDbContext db, OwnerAccess access) : IQueryHandler<GetAttachmentByIdQuery, AttachmentResponse>
{
    public async ValueTask<Result<AttachmentResponse>> Handle(GetAttachmentByIdQuery query, CancellationToken cancellationToken)
    {
        if (await AttachmentReader.LoadAsync(db, query.Id, cancellationToken) is not { } attachment)
        {
            return AttachmentErrors.NotFound;
        }

        return await access.AllowsAsync(attachment.OwnerType, OwnerAction.Read, cancellationToken) ? attachment : AttachmentErrors.Forbidden;
    }
}
