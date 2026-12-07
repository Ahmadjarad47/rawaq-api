namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary><c>start</c>: the question is stored and the answer will have this id.</summary>
public sealed record StartEvent(Guid ConversationId, Guid UserMessageId, Guid AssistantMessageId) : StreamEvent
{
    public override string EventName() => "start";
}
