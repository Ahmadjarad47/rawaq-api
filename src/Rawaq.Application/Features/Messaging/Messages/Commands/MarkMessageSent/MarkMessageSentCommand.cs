using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Messages.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.MarkMessageSent;

/// <summary>queued or failed to sent (R13). The one who queued the message may do it without any permission (R14). (If-Match).</summary>
public sealed record MarkMessageSentCommand(Guid Id, uint ExpectedVersion) : ICommand<MessageDetail>, ITransactionalCommand;
