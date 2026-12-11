using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.CancelSurvey;

internal sealed class CancelSurveyCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IMasterDataReader master, IActivityLog activity, IClock clock)
    : ICommandHandler<CancelSurveyCommand, SurveyResponse>
{
    public async ValueTask<Result<SurveyResponse>> Handle(CancelSurveyCommand command, CancellationToken cancellationToken)
    {
        var survey = await db.Surveys.FirstOrDefaultAsync(s => s.Id == command.Id, cancellationToken);
        if (survey is null)
        {
            return SurveyErrors.NotFound;
        }

        if (!survey.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (survey.Cancel(clock.UtcNow) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        activity.Write(ActivityKind.Survey, ActivityTexts.SurveyCancelled(survey.No), new ActivitySubject("surveys", survey.Id, survey.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await SurveyReader.LoadAsync(db, master, survey.Id, cancellationToken) ?? throw new InvalidOperationException("The survey that was just saved is missing.");
    }
}
