using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Commands.CreateSurvey;

internal sealed class CreateSurveyCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    INumberAllocator numbers,
    IMasterDataReader master,
    IClock clock,
    IUserContext user) : ICommandHandler<CreateSurveyCommand, CreatedSurvey>
{
    private const string NumberScope = "survey";

    public async ValueTask<Result<CreatedSurvey>> Handle(CreateSurveyCommand command, CancellationToken cancellationToken)
    {
        if (command.ClientId is { } clientId && clientId != Guid.Empty)
        {
            // R4: two requests with one client id (a retry of the offline queue) run one after the other, so the second finds the first.
            await locks.AcquireAsync("survey-client:" + clientId, cancellationToken);
            var existing = await db.Surveys.AsNoTracking().Where(s => s.ClientId == clientId).Select(s => new { s.Id, s.CreatedBy }).FirstOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                if (existing.CreatedBy is null || existing.CreatedBy != user.UserId)
                {
                    return SurveyErrors.ClientIdTaken;
                }

                var same = await SurveyReader.LoadAsync(db, master, existing.Id, cancellationToken) ?? throw new InvalidOperationException("The survey of the client id is missing.");
                return new CreatedSurvey(same, false);
            }
        }

        var resolved = await SurveyResolver.ResolveAsync(db, master, command, cancellationToken);
        if (resolved.IsFailure)
        {
            return resolved.Error;
        }

        var today = clock.Today;
        var number = await numbers.NextAsync(NumberScope, (short)today.Year, cancellationToken);
        var created = Survey.Create(Survey.FormatNo(today.Year, number), resolved.Value.Draft, resolved.Value.Openings, today);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Surveys.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var response = await SurveyReader.LoadAsync(db, master, created.Value.Id, cancellationToken) ?? throw new InvalidOperationException("The survey that was just saved is missing.");
        return new CreatedSurvey(response, true);
    }
}
