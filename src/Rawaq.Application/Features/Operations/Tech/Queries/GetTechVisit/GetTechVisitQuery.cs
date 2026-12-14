using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechVisit;

/// <summary>Spec 17 R1, R8: a scheduled or done service visit of the technician's teams; any other is <c>ServiceTicket.NotFound</c> (404).</summary>
public sealed record GetTechVisitQuery(Guid Id) : IQuery<TechVisitResponse>;
