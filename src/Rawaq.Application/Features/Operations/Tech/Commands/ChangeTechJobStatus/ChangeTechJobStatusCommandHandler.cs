using ISender = Mediator.ISender;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Commands.ChangeJobStatus;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.ChangeTechJobStatus;

internal sealed class ChangeTechJobStatusCommandHandler(TechScope scope, TechKeys keys, TechJobReader reader, ISender sender, IUnitOfWork unitOfWork)
    : ICommandHandler<ChangeTechJobStatusCommand, TechWrite<TechJobResponse>>
{
    public async ValueTask<Result<TechWrite<TechJobResponse>>> Handle(ChangeTechJobStatusCommand command, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsJobAsync(command.Id, cancellationToken))
        {
            return JobErrors.NotFound;
        }

        // R6: the key first, so a replay whose If-Match is old by now still answers 200.
        var earlier = await keys.CheckAsync(command.Key, scope.UserId, TechOperations.JobStatus, command.Id, cancellationToken);
        if (earlier.IsFailure)
        {
            return earlier.Error;
        }

        if (earlier.Value is null)
        {
            // R5: the status change of part 08 as it is, joined to this transaction.
            var moved = await sender.Send(new ChangeJobStatusCommand(command.Id, command.Status, command.ExpectedVersion), cancellationToken);
            if (moved.IsFailure)
            {
                return moved.Error;
            }

            keys.Record(command.Key, scope.UserId, TechOperations.JobStatus, command.Id);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var job = await reader.LoadAsync(command.Id, scope.UserId, cancellationToken) ?? throw new InvalidOperationException("The job that was just read is missing.");
        return new TechWrite<TechJobResponse>(job, earlier.Value is not null);
    }
}
