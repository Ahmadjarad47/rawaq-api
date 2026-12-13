using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.DeleteServiceTicket;

internal sealed class DeleteServiceTicketCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteServiceTicketCommand>
{
    public async ValueTask<Result> Handle(DeleteServiceTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await db.ServiceTickets.FirstOrDefaultAsync(t => t.Id == command.Id, cancellationToken);
        if (ticket is null)
        {
            return ServiceTicketErrors.NotFound;
        }

        if (!ticket.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (ticket.CanDelete() is { IsFailure: true } refused)
        {
            return refused;
        }

        db.ServiceTickets.Remove(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
