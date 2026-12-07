using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary>
/// A question that was accepted and stored (the lock is taken): what the runner needs to answer it. <see cref="History"/> is every earlier turn to replay plus the new
/// question; <see cref="Access"/> is the user's permissions when it started (the tools run with them, R3 of section 3).
/// </summary>
public sealed record QuestionTurn(
    Guid ConversationId,
    int Number,
    Guid UserMessageId,
    Guid AssistantMessageId,
    Guid UserId,
    string? UserName,
    DateOnly Today,
    UserAccess Access,
    IReadOnlyList<ModelMessage> History);
