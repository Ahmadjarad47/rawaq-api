using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Assistant.Questions.Common;

namespace Rawaq.Application.Features.Assistant.Questions.Commands.AskQuestion;

/// <summary>
/// R1 to R7: accepts a question in one of the current user's conversations — the assistant is on, the daily quota is not used up, the chat is idle and not full —
/// stores it, takes the lock and returns what <see cref="IAssistantTurnRunner"/> needs to answer it. Nothing is written when it fails.
/// </summary>
public sealed record AskQuestionCommand(Guid ConversationId, string? Text) : ICommand<QuestionTurn>;
