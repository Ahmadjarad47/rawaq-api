namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary>One event of the answer stream (spec 11 section 7): its SSE name and its data (serialized as JSON camelCase).</summary>
public abstract record StreamEvent
{
    /// <summary>The SSE event name (a method so it is not part of the JSON data).</summary>
    public abstract string EventName();
}
