using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Assistant.Conversations.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Queries.GetConversationById;

/// <summary>R2: one of the current user's conversations with its messages (text and tool summaries only).</summary>
public sealed record GetConversationByIdQuery(Guid Id) : IQuery<ConversationResponse>;
