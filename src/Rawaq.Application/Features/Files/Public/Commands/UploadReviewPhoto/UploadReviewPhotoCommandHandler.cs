using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Application.Features.Files.Public.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Public.Commands.UploadReviewPhoto;

internal sealed class UploadReviewPhotoCommandHandler(IApplicationDbContext db, PublicPhotoUploader uploader, IClock clock) : ICommandHandler<UploadReviewPhotoCommand, PublicPhotoResponse>
{
    public async ValueTask<Result<PublicPhotoResponse>> Handle(UploadReviewPhotoCommand command, CancellationToken cancellationToken)
    {
        if (!PublicDoorToken.IsWellFormed(command.Token))
        {
            return ReviewErrors.NotFound;
        }

        var token = command.Token;
        var review = await db.Reviews.AsNoTracking()
            .Where(r => r.PublicToken == token && r.Status != ReviewStatus.Pending)
            .Select(r => new { r.Id, r.Status, r.SubmittedAt }).FirstOrDefaultAsync(cancellationToken);
        if (review is null)
        {
            return ReviewErrors.NotFound;
        }

        if (review.Status != ReviewStatus.Submitted || review.SubmittedAt is not { } at || at < clock.UtcNow.AddHours(-AttachmentLimits.ReviewPhotoHours))
        {
            return AttachmentErrors.ReviewClosed;
        }

        return await uploader.UploadAsync(new AttachmentOwner(AttachmentOwnerType.Review, review.Id), command.FileName, command.Content, command.Length, cancellationToken);
    }
}
