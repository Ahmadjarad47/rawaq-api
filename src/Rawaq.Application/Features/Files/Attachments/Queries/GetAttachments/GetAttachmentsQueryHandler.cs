using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Queries.GetAttachments;

internal sealed class GetAttachmentsQueryHandler(IApplicationDbContext db, OwnerAccess access) : IQueryHandler<GetAttachmentsQuery, AttachmentListResponse>
{
    public async ValueTask<Result<AttachmentListResponse>> Handle(GetAttachmentsQuery query, CancellationToken cancellationToken)
    {
        if (query.OwnerType is not { } type || query.OwnerId == Guid.Empty)
        {
            return AttachmentErrors.Invalid(query.OwnerType is null ? ["ownerType"] : ["ownerId"]);
        }

        if (!await access.AllowsAsync(type, OwnerAction.Read, cancellationToken))
        {
            return AttachmentErrors.Forbidden;
        }

        var id = query.OwnerId;
        if (!await OwnerLookup.ExistsAsync(db, new AttachmentOwner(type, id), cancellationToken))
        {
            return AttachmentErrors.OwnerNotFound;
        }

        var source = db.Attachments.Where(a => a.DeletedAt == null && a.OwnerType == type && a.OwnerId == id);
        if (type == AttachmentOwnerType.Survey)
        {
            // The survey editor shows the photos of each opening: one read for all of them.
            var openings = db.Surveys.Where(s => s.Id == id).SelectMany(s => s.Openings.Select(o => o.Id));
            source = db.Attachments.Where(a => a.DeletedAt == null
                && ((a.OwnerType == type && a.OwnerId == id) || (a.OwnerType == AttachmentOwnerType.SurveyOpening && openings.Contains(a.OwnerId))));
        }

        if (query.Kind is { } kind)
        {
            source = source.Where(a => a.Kind == kind);
        }

        return new AttachmentListResponse(await AttachmentReader.ListAsync(db, source, cancellationToken));
    }
}
