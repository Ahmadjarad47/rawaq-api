using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Commands.DeleteCostProfile;

internal sealed class DeleteCostProfileCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteCostProfileCommand>
{
    public async ValueTask<Result> Handle(DeleteCostProfileCommand command, CancellationToken cancellationToken)
    {
        var profile = await db.CostProfiles.FirstOrDefaultAsync(c => c.Id == command.ProductId, cancellationToken);
        if (profile is null)
        {
            return CostProfileErrors.NotFound;
        }

        if (!profile.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        db.CostProfiles.Remove(profile);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
