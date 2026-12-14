using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Operations;
using Rawaq.Domain.Aftersales;

namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>
/// Spec 17 R1: what belongs to the signed-in technician. The teams come from part 16 (<see cref="ITechnicianTeams"/>, the active teams the user is a member of) once per request;
/// a job is theirs when its team is one of them, a visit when it is scheduled or done and its team is, a survey when its team is or they made it.
/// </summary>
internal sealed class TechScope(IUserContext user, ITechnicianTeams technicianTeams, IApplicationDbContext db)
{
    private IReadOnlyList<Guid>? _teams;

    public Guid UserId => user.UserId ?? throw new InvalidOperationException("The technician endpoints need a signed-in user.");

    public async Task<IReadOnlyList<Guid>> TeamsAsync(CancellationToken cancellationToken) =>
        _teams ??= await technicianTeams.TeamIdsAsync(UserId, cancellationToken);

    public async Task<bool> OwnsJobAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var teams = await TeamsAsync(cancellationToken);
        return teams.Count > 0 && await db.Jobs.AsNoTracking().AnyAsync(j => j.Id == jobId && teams.Contains(j.TeamId), cancellationToken);
    }

    public async Task<bool> OwnsVisitAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        var teams = await TeamsAsync(cancellationToken);
        return teams.Count > 0 && await db.ServiceTickets.AsNoTracking().AnyAsync(
            t => t.Id == ticketId && t.TeamId != null && teams.Contains(t.TeamId.Value) && t.VisitDate != null
                && (t.Status == ServiceTicketStatus.Scheduled || t.Status == ServiceTicketStatus.Done),
            cancellationToken);
    }

    public async Task<bool> OwnsSurveyAsync(Guid surveyId, CancellationToken cancellationToken)
    {
        var teams = await TeamsAsync(cancellationToken);
        var me = UserId;
        return await db.Surveys.AsNoTracking().AnyAsync(s => s.Id == surveyId && ((s.TeamId != null && teams.Contains(s.TeamId.Value)) || s.CreatedBy == me), cancellationToken);
    }

    /// <summary>R11, R12: a team named on a survey must be one of the technician's.</summary>
    public async Task<bool> IsMyTeamAsync(Guid teamId, CancellationToken cancellationToken) => (await TeamsAsync(cancellationToken)).Contains(teamId);
}
