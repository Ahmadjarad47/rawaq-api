using ISender = Mediator.ISender;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Commands.CreateSurvey;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.CreateTechSurvey;

internal sealed class CreateTechSurveyCommandHandler(IApplicationDbContext db, TechScope scope, ISender sender) : ICommandHandler<CreateTechSurveyCommand, CreatedSurvey>
{
    public async ValueTask<Result<CreatedSurvey>> Handle(CreateTechSurveyCommand c, CancellationToken cancellationToken)
    {
        var teams = await scope.TeamsAsync(cancellationToken);
        Guid? teamId = c.TeamId;
        if (teamId is { } asked && !teams.Contains(asked))
        {
            return TechErrors.TeamNotYours;
        }

        teamId ??= teams.Count > 0 ? teams[0] : null;
        var surveyor = c.Surveyor;
        if (string.IsNullOrWhiteSpace(surveyor))
        {
            var me = scope.UserId;
            surveyor = await db.Users.AsNoTracking().Where(u => u.Id == me).Select(u => u.Name).FirstOrDefaultAsync(cancellationToken);
        }

        return await sender.Send(
            new CreateSurveyCommand(c.ClientId, c.CustomerId, c.QuoteId, c.ContactName, c.Phone, c.Address, c.City, c.VisitDate, teamId, surveyor, c.Notes, c.Openings), cancellationToken);
    }
}
