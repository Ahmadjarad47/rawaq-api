using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.UpdateSurvey;

internal sealed class UpdateSurveyCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IMasterDataReader master, IClock clock, IUserContext user)
    : ICommandHandler<UpdateSurveyCommand, SurveyResponse>
{
    public async ValueTask<Result<SurveyResponse>> Handle(UpdateSurveyCommand command, CancellationToken cancellationToken)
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

        if (survey.Status != SurveyStatus.Draft)
        {
            return SurveyErrors.NotEditable;
        }

        var resolved = await SurveyResolver.ResolveAsync(db, master, command, cancellationToken);
        if (resolved.IsFailure)
        {
            return resolved.Error;
        }

        if (survey.Replace(resolved.Value.Draft, resolved.Value.Openings, clock.Today, clock.UtcNow, user.UserId) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await SurveyReader.LoadAsync(db, master, survey.Id, cancellationToken) ?? throw new InvalidOperationException("The survey that was just saved is missing.");
    }
}
