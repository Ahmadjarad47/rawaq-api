namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>A conversation with its messages, oldest first. <c>Version</c> is the ETag.</summary>
public sealed record ConversationResponse(Guid Id, string Title, int QuestionCount, DateTimeOffset CreatedAt, uint Version, IReadOnlyList<MessageResponse> Messages);
