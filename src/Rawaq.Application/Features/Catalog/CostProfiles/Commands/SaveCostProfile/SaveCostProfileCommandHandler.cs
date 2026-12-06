using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common;
using Rawaq.Application.Features.Catalog.CostProfiles.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.CostProfiles.Commands.SaveCostProfile;

internal sealed class SaveCostProfileCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<SaveCostProfileCommand, Upserted<CostProfileResponse>>
{
    public async ValueTask<Result<Upserted<CostProfileResponse>>> Handle(SaveCostProfileCommand command, CancellationToken cancellationToken)
    {
        if (CostProfile.FailedRules(command.Draft) is { Count: > 0 } failed)
        {
            return CostProfileErrors.Invalid(failed);
        }

        if (!await db.Products.AnyAsync(p => p.Id == command.ProductId, cancellationToken))
        {
            return ProductErrors.NotFound;
        }

        var profile = await db.CostProfiles.FirstOrDefaultAsync(c => c.Id == command.ProductId, cancellationToken);
        var created = profile is null;
        if (profile is null)
        {
            var made = CostProfile.Create(command.ProductId, command.Draft);
            if (made.IsFailure)
            {
                return made.Error;
            }

            profile = made.Value;
            db.CostProfiles.Add(profile);
        }
        else
        {
            if (command.ExpectedVersion is not { } expected)
            {
                return Error.MissingVersion;
            }

            if (!profile.HasVersion(expected))
            {
                return Error.StaleVersion;
            }

            if (profile.Update(command.Draft) is { IsFailure: true } invalid)
            {
                return invalid.Error;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new Upserted<CostProfileResponse>(profile.ToResponse(), created);
    }
}
