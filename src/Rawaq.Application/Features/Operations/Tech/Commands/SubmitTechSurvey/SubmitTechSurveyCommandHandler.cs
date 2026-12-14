using ISender = Mediator.ISender;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Commands.SubmitSurvey;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyById;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.SubmitTechSurvey;

internal sealed class SubmitTechSurveyCommandHandler(TechScope scope, TechKeys keys, ISender sender, IUnitOfWork unitOfWork)
    : ICommandHandler<SubmitTechSurveyCommand, TechWrite<SurveyResponse>>
{
    public async ValueTask<Result<TechWrite<SurveyResponse>>> Handle(SubmitTechSurveyCommand c, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsSurveyAsync(c.Id, cancellationToken))
        {
            return SurveyErrors.NotFound;
        }

        var earlier = await keys.CheckAsync(c.Key, scope.UserId, TechOperations.SurveySubmit, c.Id, cancellationToken);
        if (earlier.IsFailure)
        {
            return earlier.Error;
        }

        if (earlier.Value is null)
        {
            var submitted = await sender.Send(new SubmitSurveyCommand(c.Id, c.ExpectedVersion), cancellationToken);
            if (submitted.IsFailure)
            {
                return submitted.Error;
            }

            keys.Record(c.Key, scope.UserId, TechOperations.SurveySubmit, c.Id);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new TechWrite<SurveyResponse>(submitted.Value, false);
        }

        var survey = await sender.Send(new GetSurveyByIdQuery(c.Id), cancellationToken);
        return survey.IsFailure ? survey.Error : new TechWrite<SurveyResponse>(survey.Value, true);
    }
}
