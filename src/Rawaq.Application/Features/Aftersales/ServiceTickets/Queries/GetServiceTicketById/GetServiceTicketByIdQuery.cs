using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTicketById;

/// <summary>One service ticket and its version (the ETag). Not cached: it follows the writes of the office.</summary>
public sealed record GetServiceTicketByIdQuery(Guid Id) : IQuery<ServiceTicketResponse>;
