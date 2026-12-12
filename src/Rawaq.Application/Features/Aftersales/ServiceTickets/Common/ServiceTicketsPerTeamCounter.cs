using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Common;

/// <summary>Source <c>service-tickets</c> for a team delete (spec 19 section 2.5): the tickets scheduled to the team (index <c>ix_service_tickets_team_visit</c>).</summary>
internal sealed class ServiceTicketsPerTeamCounter(IApplicationDbContext db) : IUsageCounter<Team>
{
    public string Source => "service-tickets";

    public Task<int> CountAsync(Team target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.ServiceTickets.CountAsync(t => t.TeamId == id, cancellationToken);
    }
}
