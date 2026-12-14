namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary><c>GET /tech/agenda</c> (spec 17 R3): the business day, the period (seven days back to fourteen ahead) and its items split into today, upcoming (ascending) and recent (newest first).</summary>
public sealed record AgendaResponse(DateOnly Date, DateOnly From, DateOnly To, IReadOnlyList<AgendaItem> Today, IReadOnlyList<AgendaItem> Upcoming, IReadOnlyList<AgendaItem> Recent);
