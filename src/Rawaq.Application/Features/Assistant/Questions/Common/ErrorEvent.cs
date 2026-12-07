namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary><c>error</c>: the answer failed (R11); what was written so far is stored as <c>failed</c> and the stream ends.</summary>
public sealed record ErrorEvent(string Code, string Title, string Detail) : StreamEvent
{
    public override string EventName() => "error";
}
