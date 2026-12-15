using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Products.Commands.UpdateProduct;

internal sealed class UpdateProductCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock, IUserContext user, ProductMediaReader media)
    : ICommandHandler<UpdateProductCommand, ProductResponse>
{
    public async ValueTask<Result<ProductResponse>> Handle(UpdateProductCommand command, CancellationToken cancellationToken)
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

        var draft = command.Draft;
        if (Product.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureReferencesAsync(draft, product, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        var slug = await db.ResolveSlugAsync(draft, product, cancellationToken);
        if (slug.IsFailure)
        {
            return slug.Error;
        }

        if (product.Update(draft, slug.Value, clock.UtcNow, user.UserId) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return product.ToResponse(await media.DetailAsync(product.Id, publicOnly: false, cancellationToken));
    }
}
