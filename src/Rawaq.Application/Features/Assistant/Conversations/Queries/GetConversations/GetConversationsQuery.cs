using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Assistant.Conversations.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Queries.GetConversations;

/// <summary>R2: the current user's conversations, last message first, by cursor (<c>Limit</c> 20 by default, 50 at most).</summary>
public sealed record GetConversationsQuery(string? After, int? Limit) : IQuery<CursorPage<ConversationListItem>>
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
}
