namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>One tool call of an answer (stored in <c>messages.tools</c>): name, Arabic label, success, refused for permission, duration.</summary>
public sealed record ToolUseSummary(string Name, string Label, bool Ok, bool Denied, int Ms);
