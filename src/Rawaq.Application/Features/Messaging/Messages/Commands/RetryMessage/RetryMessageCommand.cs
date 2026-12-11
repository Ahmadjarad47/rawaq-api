using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Messages.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.RetryMessage;

/// <summary>failed to queued again (R13). Needs the subject permission or customers.edit, not the owner rule (R14). (If-Match).</summary>
public sealed record RetryMessageCommand(Guid Id, uint ExpectedVersion) : ICommand<MessageDetail>, ITransactionalCommand;
