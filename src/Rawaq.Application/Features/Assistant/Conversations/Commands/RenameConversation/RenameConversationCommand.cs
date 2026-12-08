using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Assistant.Conversations.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Commands.RenameConversation;

/// <summary>Renames one of the current user's conversations (If-Match).</summary>
public sealed record RenameConversationCommand(Guid Id, string? Title, uint ExpectedVersion) : ICommand<ConversationListItem>;
