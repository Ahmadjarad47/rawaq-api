using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rawaq.Application.Abstractions.Assistant;

/// <summary>
/// A content block, independent of the SDK, stored in <c>assistant.messages.blocks</c> and replayed unchanged (thinking blocks keep their signature:
/// the model checks them). The <c>type</c> names are the API's.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TextBlock), "text")]
[JsonDerivedType(typeof(ThinkingBlock), "thinking")]
[JsonDerivedType(typeof(RedactedThinkingBlock), "redacted_thinking")]
[JsonDerivedType(typeof(ToolUseBlock), "tool_use")]
[JsonDerivedType(typeof(ToolResultBlock), "tool_result")]
[JsonDerivedType(typeof(FallbackBlock), "fallback")]
public abstract record ModelBlock;

public sealed record TextBlock(string Text) : ModelBlock;

public sealed record ThinkingBlock(string Thinking, string Signature) : ModelBlock;

public sealed record RedactedThinkingBlock(string Data) : ModelBlock;

/// <summary>A tool call of the model; <see cref="Input"/> is the JSON object it sent.</summary>
public sealed record ToolUseBlock(string Id, string Name, JsonElement Input) : ModelBlock;

/// <summary>Our answer to a tool call: JSON text, or an Arabic message when <see cref="IsError"/>.</summary>
public sealed record ToolResultBlock(string ToolUseId, string Content, bool IsError) : ModelBlock;

/// <summary>The marker the API puts where a fallback model took over (server-side fallbacks); echoed back as received.</summary>
public sealed record FallbackBlock(JsonElement Raw) : ModelBlock;
