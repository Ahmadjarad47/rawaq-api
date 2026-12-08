using Rawaq.Domain.Assistant;

namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>A message as people read it: its text and, for an answer, the tools it used (never the raw model blocks).</summary>
public sealed record MessageResponse(Guid Id, int Seq, MessageRole Role, string Text, IReadOnlyList<ToolUseSummary> Tools, MessageStatus Status, DateTimeOffset CreatedAt);
