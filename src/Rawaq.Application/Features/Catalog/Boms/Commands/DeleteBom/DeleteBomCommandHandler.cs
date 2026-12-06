using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Boms.Commands.DeleteBom;

internal sealed class DeleteBomCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteBomCommand>
{
    public async ValueTask<Result> Handle(DeleteBomCommand command, CancellationToken cancellationToken)
    {
        var bom = await db.Boms.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == command.ProductId, cancellationToken);
        if (bom is null)
        {
            return BomErrors.NotFound;
        }

        if (!bom.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        db.Boms.Remove(bom);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
