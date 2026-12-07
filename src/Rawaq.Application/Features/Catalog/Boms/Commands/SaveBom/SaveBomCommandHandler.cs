using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common;
using Rawaq.Application.Features.Catalog.Boms.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Catalog.Boms.Commands.SaveBom;

internal sealed class SaveBomCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    BomCosting costing,
    UserGuards guards,
    IClock clock,
    IUserContext user) : ICommandHandler<SaveBomCommand, Upserted<BomResponse>>
{
    public async ValueTask<Result<Upserted<BomResponse>>> Handle(SaveBomCommand command, CancellationToken cancellationToken)
    {
        if (Bom.Validate(command.Draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (!await db.Products.AnyAsync(p => p.Id == command.ProductId, cancellationToken))
        {
            return ProductErrors.NotFound;
        }

        // Not loading the lines: a save replaces them all, and the stored ones are deleted below before the new ones are inserted.
        var bom = await db.Boms.FirstOrDefaultAsync(b => b.Id == command.ProductId, cancellationToken);
        if (bom is null)
        {
            // R14: the first save needs bom.create on top of the bom.edit the endpoint asks for.
            if (!await guards.HasPermissionAsync(Permissions.BomCreate, cancellationToken))
            {
                return Error.Forbidden("Auth.Forbidden", "ليست لديك صلاحية تنفيذ هذا الإجراء.");
            }
        }
        else if (command.ExpectedVersion is not { } expected)
        {
            return Error.MissingVersion;
        }
        else if (!bom.HasVersion(expected))
        {
            return Error.StaleVersion;
        }

        // R13: every material has to exist in the stock (skipped while the inventory part is not there).
        var itemIds = command.Draft.Lines.Select(l => l.ItemId).Distinct().ToList();
        var items = await costing.ItemsAsync(itemIds, cancellationToken);
        if (costing.Available && itemIds.Where(id => !items.ContainsKey(id)).ToList() is { Count: > 0 } missing)
        {
            return BomErrors.UnknownStockItem(missing);
        }

        // R3 (part 12): a line colour has to be one of the product's colours.
        if (command.Draft.Lines.Any(l => !string.IsNullOrWhiteSpace(l.Color)))
        {
            var colors = await db.Set<ProductColor>().AsNoTracking()
                .Where(c => c.ProductId == command.ProductId).OrderBy(c => c.SortOrder).Select(c => c.Color).ToListAsync(cancellationToken);
            if (command.Draft.Lines.Any(l => !string.IsNullOrWhiteSpace(l.Color) && !colors.Contains(l.Color.Trim())))
            {
                return BomErrors.UnknownColor(colors);
            }
        }

        var created = bom is null;
        if (bom is null)
        {
            var made = Bom.Create(command.ProductId, command.Draft);
            if (made.IsFailure)
            {
                return made.Error;
            }

            bom = made.Value;
            db.Boms.Add(bom);
        }
        else
        {
            await db.Set<BomLine>().Where(l => l.ProductId == command.ProductId).ExecuteDeleteAsync(cancellationToken);
            if (bom.Update(command.Draft, clock.UtcNow, user.UserId) is { IsFailure: true } failed)
            {
                return failed.Error;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new Upserted<BomResponse>(costing.ToResponse(bom, items, await costing.ColorCountAsync(command.ProductId, cancellationToken)), created);
    }
}
