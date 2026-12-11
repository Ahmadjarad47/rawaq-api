using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Messages.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.CancelMessage;

internal sealed class CancelMessageCommandHandler(MessageTransitions transitions) : ICommandHandler<CancelMessageCommand, MessageDetail>
{
    public async ValueTask<Result<MessageDetail>> Handle(CancelMessageCommand command, CancellationToken cancellationToken) =>
        await transitions.ApplyAsync(command.Id, command.ExpectedVersion, true, m => m.Cancel(), cancellationToken);
}
