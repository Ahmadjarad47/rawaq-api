using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Public.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Public.Queries.GetPublicFileLimits;

internal sealed class GetPublicFileLimitsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetPublicFileLimitsQuery, PublicFileLimitsResponse>
{
    public async ValueTask<Result<PublicFileLimitsResponse>> Handle(GetPublicFileLimitsQuery query, CancellationToken cancellationToken)
    {
        int limit = await db.AppSettings.AsNoTracking().Select(s => s.PublicPhotoLimit).FirstAsync(cancellationToken);
        return new PublicFileLimitsResponse(limit, AttachmentLimits.MaxPublicPhotoBytes, AttachmentLimits.AcceptedFor(AttachmentKind.Photo));
    }
}
