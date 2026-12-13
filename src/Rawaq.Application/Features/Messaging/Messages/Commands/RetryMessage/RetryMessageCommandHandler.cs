using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Messages.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.RetryMessage;

internal sealed class RetryMessageCommandHandler(MessageTransitions transitions) : ICommandHandler<RetryMessageCommand, MessageDetail>
{
    public async ValueTask<Result<MessageDetail>> Handle(RetryMessageCommand command, CancellationToken cancellationToken) =>
        await transitions.ApplyAsync(command.Id, command.ExpectedVersion, false, m => m.Retry(), cancellationToken);
}
