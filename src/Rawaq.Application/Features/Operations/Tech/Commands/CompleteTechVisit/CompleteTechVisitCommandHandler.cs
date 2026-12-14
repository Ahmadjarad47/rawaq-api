using ISender = Mediator.ISender;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ChangeServiceTicketStatus;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.CompleteTechVisit;

internal sealed class CompleteTechVisitCommandHandler(TechScope scope, TechKeys keys, TechVisitReader reader, ISender sender, IUnitOfWork unitOfWork)
    : ICommandHandler<CompleteTechVisitCommand, TechWrite<TechVisitResponse>>
{
    public async ValueTask<Result<TechWrite<TechVisitResponse>>> Handle(CompleteTechVisitCommand command, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsVisitAsync(command.Id, cancellationToken))
        {
            return ServiceTicketErrors.NotFound;
        }

        var earlier = await keys.CheckAsync(command.Key, scope.UserId, TechOperations.VisitDone, command.Id, cancellationToken);
        if (earlier.IsFailure)
        {
            return earlier.Error;
        }

        if (earlier.Value is null)
        {
            var done = await sender.Send(
                new ChangeServiceTicketStatusCommand(command.Id, ServiceTicketStatus.Done, command.ResolutionNote, command.ChargeAmount, command.ExpectedVersion), cancellationToken);
            if (done.IsFailure)
            {
                return done.Error;
            }

            keys.Record(command.Key, scope.UserId, TechOperations.VisitDone, command.Id);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var visit = await reader.LoadAsync(command.Id, scope.UserId, cancellationToken) ?? throw new InvalidOperationException("The visit that was just read is missing.");
        return new TechWrite<TechVisitResponse>(visit, earlier.Value is not null);
    }
}
