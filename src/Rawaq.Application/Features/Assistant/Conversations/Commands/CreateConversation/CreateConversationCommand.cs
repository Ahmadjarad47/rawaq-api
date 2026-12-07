using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Assistant.Conversations.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Commands.CreateConversation;

/// <summary>A new, empty conversation of the current user; without a title it takes the start of its first question.</summary>
public sealed record CreateConversationCommand(string? Title) : ICommand<ConversationListItem>;
