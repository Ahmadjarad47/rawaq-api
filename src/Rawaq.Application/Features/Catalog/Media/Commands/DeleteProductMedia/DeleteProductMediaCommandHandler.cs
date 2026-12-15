using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Commands.DeleteProductMedia;

/// <summary>The deleted cover is saved first and the promoted photo second (the one-cover index is checked row by row, <see cref="CoverSave"/>).</summary>
internal sealed class DeleteProductMediaCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock, IUserContext user)
    : ICommandHandler<DeleteProductMediaCommand>
{
    public async ValueTask<Result> Handle(DeleteProductMediaCommand command, CancellationToken cancellationToken)
    {
        var media = await db.ProductMedia.FirstOrDefaultAsync(
            m => m.Id == command.MediaId && m.ProductId == command.ProductId && m.DeletedAt == null, cancellationToken);
        if (media is null)
        {
            return ProductMediaErrors.NotFound;
        }

        if (!media.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var wasCover = media.IsCover;
        var now = clock.UtcNow;
        media.Delete(now, user.UserId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!wasCover)
        {
            return Result.Success();
        }

        var next = await db.ProductMedia
            .Where(m => m.ProductId == command.ProductId && m.Kind == MediaKind.Photo && m.DeletedAt == null)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (next is null)
        {
            return Result.Success();
        }

        next.SetCover(true, now, user.UserId);
        return await unitOfWork.SaveCoverChangeAsync(media, cancellationToken);
    }
}
