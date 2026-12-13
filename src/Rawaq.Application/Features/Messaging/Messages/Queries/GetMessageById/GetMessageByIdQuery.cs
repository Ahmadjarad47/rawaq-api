using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Messages.Common;

namespace Rawaq.Application.Features.Messaging.Messages.Queries.GetMessageById;

/// <summary>One outbound message in full (customers.view, or the one who queued it). <c>Message.NotFound</c> otherwise.</summary>
public sealed record GetMessageByIdQuery(Guid Id) : IQuery<MessageDetail>;
