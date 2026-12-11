using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.DeleteSurvey;

internal sealed class DeleteSurveyCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteSurveyCommand>
{
    public async ValueTask<Result> Handle(DeleteSurveyCommand command, CancellationToken cancellationToken)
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

        if (survey.CanDelete() is { IsFailure: true } refused)
        {
            return refused;
        }

        db.Surveys.Remove(survey);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
