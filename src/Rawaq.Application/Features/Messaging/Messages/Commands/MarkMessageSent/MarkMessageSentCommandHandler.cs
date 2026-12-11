using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Messages.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.MarkMessageSent;

internal sealed class MarkMessageSentCommandHandler(MessageTransitions transitions, IClock clock, IUserContext user) : ICommandHandler<MarkMessageSentCommand, MessageDetail>
{
    public async ValueTask<Result<MessageDetail>> Handle(MarkMessageSentCommand command, CancellationToken cancellationToken) =>
        await transitions.ApplyAsync(command.Id, command.ExpectedVersion, true, m => m.MarkSent(clock.UtcNow, user.UserId), cancellationToken);
}
