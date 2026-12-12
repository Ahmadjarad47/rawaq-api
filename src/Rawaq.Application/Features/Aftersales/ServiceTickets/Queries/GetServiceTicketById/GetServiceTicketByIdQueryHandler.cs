using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTicketById;

internal sealed class GetServiceTicketByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetServiceTicketByIdQuery, ServiceTicketResponse>
{
    public async ValueTask<Result<ServiceTicketResponse>> Handle(GetServiceTicketByIdQuery query, CancellationToken cancellationToken) =>
        await ServiceTicketReader.LoadAsync(db, query.Id, cancellationToken) is { } ticket ? ticket : ServiceTicketErrors.NotFound;
}
