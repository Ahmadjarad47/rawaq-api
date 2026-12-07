using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Assistant.Conversations.Commands.DeleteConversation;

/// <summary>Deletes one of the current user's conversations with its messages (If-Match). Refused while a question is being answered (R4).</summary>
public sealed record DeleteConversationCommand(Guid Id, uint ExpectedVersion) : ICommand;
