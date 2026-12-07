using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Features.Operations.Common;

internal static class OrderStates
{
    /// <summary>Reads the order as it stands now (inside the caller transaction, so it sees what was just saved): one indexed read, no tracking.</summary>
    public static Task<OrderStateResponse?> LoadAsync(IApplicationDbContext db, Guid orderId, CancellationToken cancellationToken) =>
        db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new OrderStateResponse(o.Id, o.Stage, o.Status, o.Version)).FirstOrDefaultAsync(cancellationToken);
}
