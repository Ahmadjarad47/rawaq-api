using Rawaq.Application.Abstractions.Assistant;

namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary><c>done</c>: the answer is stored; the stream ends.</summary>
public sealed record DoneEvent(Guid AssistantMessageId, string Status, string? StopReason, ModelUsage Usage) : StreamEvent
{
    public override string EventName() => "done";
}
