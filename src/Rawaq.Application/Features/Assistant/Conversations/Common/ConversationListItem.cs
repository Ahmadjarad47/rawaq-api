using Rawaq.Domain.Assistant;

namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>A conversation in the list. <c>Version</c> is the ETag.</summary>
public sealed record ConversationListItem(Guid Id, string Title, int QuestionCount, DateTimeOffset LastMessageAt, uint Version)
{
    public static ConversationListItem From(Conversation c) => new(c.Id, c.Title, c.QuestionCount, c.LastMessageAt, c.Version);
}
