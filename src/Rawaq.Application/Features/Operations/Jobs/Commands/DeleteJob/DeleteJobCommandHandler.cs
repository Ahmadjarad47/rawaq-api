using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.DeleteJob;

internal sealed class DeleteJobCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteJobCommand>
{
    public async ValueTask<Result> Handle(DeleteJobCommand command, CancellationToken cancellationToken)
    {
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == command.Id, cancellationToken);
        if (job is null)
        {
            return JobErrors.NotFound;
        }

        if (!job.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (job.CanDelete() is { IsFailure: true } refused)
        {
            return refused;
        }

        db.Jobs.Remove(job);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
