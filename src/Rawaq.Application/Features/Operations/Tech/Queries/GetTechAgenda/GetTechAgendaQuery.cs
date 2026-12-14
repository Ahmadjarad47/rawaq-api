using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechAgenda;

/// <summary>
/// Spec 17 R3: the jobs (every status) and, for <c>aftersales.view</c>, the scheduled or done service visits of the technician's teams from seven days back to fourteen ahead (Kuwait),
/// split into today, upcoming (ascending) and recent (newest first); by date, half of the day (morning first), then order number.
/// </summary>
public sealed record GetTechAgendaQuery : IQuery<AgendaResponse>;
