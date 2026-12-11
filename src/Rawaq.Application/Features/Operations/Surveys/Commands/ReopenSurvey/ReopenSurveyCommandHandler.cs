using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.ReopenSurvey;

internal sealed class ReopenSurveyCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IMasterDataReader master)
    : ICommandHandler<ReopenSurveyCommand, SurveyResponse>
{
    public async ValueTask<Result<SurveyResponse>> Handle(ReopenSurveyCommand command, CancellationToken cancellationToken)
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

        if (survey.Reopen() is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await SurveyReader.LoadAsync(db, master, survey.Id, cancellationToken) ?? throw new InvalidOperationException("The survey that was just saved is missing.");
    }
}
