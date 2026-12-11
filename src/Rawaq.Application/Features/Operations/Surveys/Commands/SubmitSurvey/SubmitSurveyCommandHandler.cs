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

namespace Rawaq.Application.Features.Operations.Surveys.Commands.SubmitSurvey;

internal sealed class SubmitSurveyCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IMasterDataReader master, IActivityLog activity, IClock clock)
    : ICommandHandler<SubmitSurveyCommand, SurveyResponse>
{
    public async ValueTask<Result<SurveyResponse>> Handle(SubmitSurveyCommand command, CancellationToken cancellationToken)
    {
        var survey = await db.Surveys.Include(s => s.Openings).FirstOrDefaultAsync(s => s.Id == command.Id, cancellationToken);
        if (survey is null)
        {
            return SurveyErrors.NotFound;
        }

        if (!survey.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var limits = (await master.GetSettingsAsync(cancellationToken)).Sizes;
        if (survey.Submit(limits, clock.UtcNow) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        activity.Write(ActivityKind.Survey, ActivityTexts.SurveySubmitted(survey.No, survey.Openings.Count), new ActivitySubject("surveys", survey.Id, survey.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await SurveyReader.LoadAsync(db, master, survey.Id, cancellationToken) ?? throw new InvalidOperationException("The survey that was just saved is missing.");
    }
}
