namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary><c>tool</c>: a tool call started (<c>running</c>) or ended (<c>done</c>, <c>error</c>, <c>denied</c>).</summary>
public sealed record ToolEvent(string CallId, string Name, string Label, string Status, int? Ms) : StreamEvent
{
    public const string Running = "running";
    public const string Done = "done";
    public const string Failed = "error";
    public const string Denied = "denied";

    public override string EventName() => "tool";
}
