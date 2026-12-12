using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Aftersales.Reviews.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.Reviews.Commands.ModerateReview;

internal sealed class ModerateReviewCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IPublicSiteLinks links, IClock clock, IUserContext user)
    : ICommandHandler<ModerateReviewCommand, ReviewResponse>
{
    public async ValueTask<Result<ReviewResponse>> Handle(ModerateReviewCommand command, CancellationToken cancellationToken)
    {
        var review = await db.Reviews.FirstOrDefaultAsync(r => r.Id == command.Id, cancellationToken);
        if (review is null)
        {
            return ReviewErrors.NotFound;
        }

        if (!review.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (review.Moderate(command.Action!.Value, command.Note, clock.UtcNow, user.UserId) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ReviewReader.LoadAsync(db, links, review.Id, cancellationToken) ?? throw new InvalidOperationException("The review that was just saved is missing.");
    }
}
