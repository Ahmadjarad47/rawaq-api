using System.Text.Json;

namespace Rawaq.Application.Abstractions.Assistant;

/// <summary>
/// One call to the model. <see cref="System"/> and <see cref="Tools"/> are stable (the cached prefix); <see cref="Messages"/> is the whole history, replayed as stored.
/// <see cref="AllowTools"/> false asks for a final answer without tool calls (R8).
/// </summary>
public sealed record ModelRequest(string System, IReadOnlyList<ModelToolDefinition> Tools, IReadOnlyList<ModelMessage> Messages, bool AllowTools);

/// <summary>A tool as the model sees it: name, description and a strict JSON schema of its input.</summary>
public sealed record ModelToolDefinition(string Name, string Description, JsonElement InputSchema);

/// <summary>One turn of the conversation as the model API sees it: <c>user</c> or <c>assistant</c> with its content blocks.</summary>
public sealed record ModelMessage(string Role, IReadOnlyList<ModelBlock> Content)
{
    public const string User = "user";
    public const string Assistant = "assistant";
}

/// <summary>The tokens of one or more calls.</summary>
public sealed record ModelUsage(int InputTokens, int OutputTokens, int CacheReadTokens, int CacheWriteTokens)
{
    public static readonly ModelUsage Zero = new(0, 0, 0, 0);

    public ModelUsage Add(ModelUsage other) => new(
        InputTokens + other.InputTokens,
        OutputTokens + other.OutputTokens,
        CacheReadTokens + other.CacheReadTokens,
        CacheWriteTokens + other.CacheWriteTokens);
}
