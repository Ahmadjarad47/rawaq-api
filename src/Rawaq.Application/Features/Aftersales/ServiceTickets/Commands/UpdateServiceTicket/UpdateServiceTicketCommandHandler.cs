using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.UpdateServiceTicket;

internal sealed class UpdateServiceTicketCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<UpdateServiceTicketCommand, ServiceTicketResponse>
{
    public async ValueTask<Result<ServiceTicketResponse>> Handle(UpdateServiceTicketCommand command, CancellationToken cancellationToken)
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

        if (ticket.Update(command.ContactName, command.ContactPhone, command.Description, command.InWarranty!.Value, command.ChargeAmount, command.StaffNote) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ServiceTicketReader.LoadAsync(db, ticket.Id, cancellationToken) ?? throw new InvalidOperationException("The service ticket that was just saved is missing.");
    }
}
