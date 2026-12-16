using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Products.Commands.CreateProduct;

internal sealed class CreateProductCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProductCommand, ProductResponse>
{
    public async ValueTask<Result<ProductResponse>> Handle(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var draft = command.Draft;
        if (Product.Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureReferencesAsync(draft, null, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        var slug = await db.ResolveSlugAsync(draft, null, cancellationToken);
        if (slug.IsFailure)
        {
            return slug.Error;
        }

        var created = Product.Create(draft, slug.Value);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Products.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse(MediaDetail.Empty);
    }
}
