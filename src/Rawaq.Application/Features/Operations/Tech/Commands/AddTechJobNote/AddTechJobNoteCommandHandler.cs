using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.AddTechJobNote;

internal sealed class AddTechJobNoteCommandHandler(IApplicationDbContext db, TechScope scope, TechKeys keys, FieldNoteWriter writer, IActivityLog activity)
    : ICommandHandler<AddTechJobNoteCommand, TechWrite<FieldNoteResponse>>
{
    public async ValueTask<Result<TechWrite<FieldNoteResponse>>> Handle(AddTechJobNoteCommand command, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsJobAsync(command.JobId, cancellationToken))
        {
            return JobErrors.NotFound;
        }

        var earlier = await keys.CheckAsync(command.Key, scope.UserId, TechOperations.JobNote, command.JobId, cancellationToken);
        if (earlier.IsFailure)
        {
            return earlier.Error;
        }

        if (earlier.Value is { } replay)
        {
            return await writer.ReplayAsync(replay, cancellationToken);
        }

        var added = await writer.AddAsync(command.JobId, null, command.Text, cancellationToken);
        if (added.IsFailure)
        {
            return added.Error;
        }

        var note = added.Value;
        var orderNo = await (from j in db.Jobs.AsNoTracking() where j.Id == command.JobId join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id select o.No).FirstAsync(cancellationToken);
        activity.Write(ActivityKind.Delivery, ActivityTexts.FieldNoteOnJob(orderNo, note.AuthorName, note.Text), new ActivitySubject("jobs", command.JobId, orderNo));
        return await writer.SaveAsync(note, command.Key, TechOperations.JobNote, command.JobId, cancellationToken);
    }
}
