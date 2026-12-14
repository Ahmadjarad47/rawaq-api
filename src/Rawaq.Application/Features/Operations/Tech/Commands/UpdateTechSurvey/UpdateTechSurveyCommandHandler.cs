using ISender = Mediator.ISender;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Commands.UpdateSurvey;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyById;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.UpdateTechSurvey;

internal sealed class UpdateTechSurveyCommandHandler(IApplicationDbContext db, TechScope scope, TechKeys keys, ISender sender, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateTechSurveyCommand, TechWrite<SurveyResponse>>
{
    public async ValueTask<Result<TechWrite<SurveyResponse>>> Handle(UpdateTechSurveyCommand c, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsSurveyAsync(c.Id, cancellationToken))
        {
            return SurveyErrors.NotFound;
        }

        var earlier = await keys.CheckAsync(c.Key, scope.UserId, TechOperations.SurveyUpdate, c.Id, cancellationToken);
        if (earlier.IsFailure)
        {
            return earlier.Error;
        }

        if (earlier.Value is null)
        {
            // R12: the team may stay what it is; a different one must be the technician's.
            var current = await db.Surveys.AsNoTracking().Where(s => s.Id == c.Id).Select(s => s.TeamId).FirstAsync(cancellationToken);
            if (c.TeamId is { } team && team != current && !await scope.IsMyTeamAsync(team, cancellationToken))
            {
                return TechErrors.TeamNotYours;
            }

            var saved = await sender.Send(
                new UpdateSurveyCommand(c.Id, c.ClientId, c.CustomerId, c.QuoteId, c.ContactName, c.Phone, c.Address, c.City, c.VisitDate, c.TeamId, c.Surveyor, c.Notes, c.Openings, c.ExpectedVersion),
                cancellationToken);
            if (saved.IsFailure)
            {
                return saved.Error;
            }

            keys.Record(c.Key, scope.UserId, TechOperations.SurveyUpdate, c.Id);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var survey = await sender.Send(new GetSurveyByIdQuery(c.Id), cancellationToken);
        return survey.IsFailure ? survey.Error : new TechWrite<SurveyResponse>(survey.Value, earlier.Value is not null);
    }
}
