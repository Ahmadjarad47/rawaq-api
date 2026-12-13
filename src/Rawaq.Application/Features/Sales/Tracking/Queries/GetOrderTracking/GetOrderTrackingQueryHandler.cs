using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.PublicSite;
using Rawaq.Application.Features.Sales.Tracking.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Queries.GetOrderTracking;

internal sealed class GetOrderTrackingQueryHandler(IApplicationDbContext db, IPublicSiteLinks links) : IQueryHandler<GetOrderTrackingQuery, OrderTrackingResponse>
{
    public async ValueTask<Result<OrderTrackingResponse>> Handle(GetOrderTrackingQuery query, CancellationToken cancellationToken) =>
        await OrderTrackingReader.LoadAsync(db, links, query.OrderId, cancellationToken) is { } found ? found : OrderErrors.NotFound;
}
