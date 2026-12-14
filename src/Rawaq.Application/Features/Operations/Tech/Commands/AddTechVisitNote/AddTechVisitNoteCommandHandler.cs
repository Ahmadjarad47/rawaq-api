using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.AddTechVisitNote;

internal sealed class AddTechVisitNoteCommandHandler(IApplicationDbContext db, TechScope scope, TechKeys keys, FieldNoteWriter writer, IActivityLog activity)
    : ICommandHandler<AddTechVisitNoteCommand, TechWrite<FieldNoteResponse>>
{
    public async ValueTask<Result<TechWrite<FieldNoteResponse>>> Handle(AddTechVisitNoteCommand command, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsVisitAsync(command.TicketId, cancellationToken))
        {
            return ServiceTicketErrors.NotFound;
        }

        var earlier = await keys.CheckAsync(command.Key, scope.UserId, TechOperations.VisitNote, command.TicketId, cancellationToken);
        if (earlier.IsFailure)
        {
            return earlier.Error;
        }

        if (earlier.Value is { } replay)
        {
            return await writer.ReplayAsync(replay, cancellationToken);
        }

        var added = await writer.AddAsync(null, command.TicketId, command.Text, cancellationToken);
        if (added.IsFailure)
        {
            return added.Error;
        }

        var note = added.Value;
        var ticketNo = await db.ServiceTickets.AsNoTracking().Where(t => t.Id == command.TicketId).Select(t => t.No).FirstAsync(cancellationToken);
        activity.Write(ActivityKind.Service, ActivityTexts.FieldNoteOnVisit(ticketNo, note.AuthorName, note.Text), new ActivitySubject("service-tickets", command.TicketId, ticketNo));
        return await writer.SaveAsync(note, command.Key, TechOperations.VisitNote, command.TicketId, cancellationToken);
    }
}
