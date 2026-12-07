using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Quality.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Quality.Queries.GetQualityChecklist;

internal sealed class GetQualityChecklistQueryHandler(IApplicationDbContext db, IMasterDataReader masterData)
    : IQueryHandler<GetQualityChecklistQuery, IReadOnlyList<ChecklistItemResponse>>
{
    public async ValueTask<Result<IReadOnlyList<ChecklistItemResponse>>> Handle(GetQualityChecklistQuery query, CancellationToken cancellationToken)
    {
        var orderId = query.OrderId!.Value;
        if (!await db.Orders.AsNoTracking().AnyAsync(o => o.Id == orderId, cancellationToken))
        {
            return OrderErrors.NotFound;
        }

        // R7: the door types of the order's products, and the material of each type (PVC or WPVC): both can scope a check item.
        var types = await (from i in db.Set<OrderItem>().AsNoTracking()
                           where i.OrderId == orderId
                           join p in db.Products.AsNoTracking() on i.ProductId equals p.Id
                           select p.Type).Distinct().ToListAsync(cancellationToken);
        var doorTypes = await masterData.GetLookupsAsync(LookupKinds.DoorType, cancellationToken);
        var keys = new HashSet<string>(types, StringComparer.Ordinal);
        foreach (var code in types)
        {
            if (doorTypes.FirstOrDefault(t => t.Code == code)?.Material is { } material)
            {
                keys.Add(material);
            }
        }

        var items = (await masterData.GetLookupsAsync(LookupKinds.CheckItem, cancellationToken))
            .Where(i => i.Active && (i.Types is not { Count: > 0 } || i.Types.Any(keys.Contains)))
            .Select(i => new ChecklistItemResponse(i.Code, i.Ar, i.En, i.Category))
            .ToList();
        return Result.Success<IReadOnlyList<ChecklistItemResponse>>(items);
    }
}
