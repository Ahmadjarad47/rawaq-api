using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Usage;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Products.Commands.DeleteProduct;

internal sealed class DeleteProductCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IEnumerable<IUsageCounter<Product>> counters) : ICommandHandler<DeleteProductCommand>
{
    public async ValueTask<Result> Handle(DeleteProductCommand command, CancellationToken cancellationToken)
    {
        var product = await db.Products.Include(p => p.Colors).FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);
        if (product is null)
        {
            return ProductErrors.NotFound;
        }

        if (!product.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var usage = await UsageCollector.CollectAsync(counters, product, cancellationToken);
        if (usage.Count > 0)
        {
            return ProductErrors.InUse(usage);
        }

        // The colours, the cost profile and the BOM are loaded and removed one by one so the change tracker sees every deletion
        // (audit rows, outbox events, cache tags), even though the foreign keys would cascade.
        var profile = await db.CostProfiles.FirstOrDefaultAsync(c => c.Id == product.Id, cancellationToken);
        var bom = await db.Boms.Include(b => b.Lines).FirstOrDefaultAsync(b => b.Id == product.Id, cancellationToken);
        if (profile is not null)
        {
            db.CostProfiles.Remove(profile);
        }

        if (bom is not null)
        {
            db.Boms.Remove(bom);
        }

        db.Products.Remove(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
