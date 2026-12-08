namespace Rawaq.Api.Endpoints.Assistant.Conversations.CreateConversation;

/// <summary>An optional title (up to 120 characters).</summary>
public sealed record CreateConversationRequest(string? Title);
