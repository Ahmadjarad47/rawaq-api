using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Messages.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Commands.CancelMessage;

/// <summary>queued to cancelled (R13). The one who queued the message may do it (R14). (If-Match).</summary>
public sealed record CancelMessageCommand(Guid Id, uint ExpectedVersion) : ICommand<MessageDetail>, ITransactionalCommand;
