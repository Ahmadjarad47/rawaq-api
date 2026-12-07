namespace Rawaq.Api.Endpoints.Assistant.Conversations.RenameConversation;

/// <summary>The new title (1 to 120 characters).</summary>
public sealed record RenameConversationRequest(string? Title);
