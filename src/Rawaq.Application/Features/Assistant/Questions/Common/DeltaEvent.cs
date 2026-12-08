namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary><c>delta</c>: the next piece of the answer text.</summary>
public sealed record DeltaEvent(string Text) : StreamEvent
{
    public override string EventName() => "delta";
}
